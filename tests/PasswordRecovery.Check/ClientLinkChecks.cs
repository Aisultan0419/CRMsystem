using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CRMsystem.Data;
using CRMsystem.ExternalServices;
using CRMsystem.Models;
using CRMsystem.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

internal static class ClientLinkChecks
{
    static void Check(bool value, string name)
    {
        if (!value) throw new Exception(name);
        Console.WriteLine("PASS client link: " + name);
    }

    public static async Task<List<string>> Run(CRMsystemDbContext db, HttpClient http, Guid company, Guid other,
        Guid branch, string owner, string manager, string technician)
    {
        var hasher = new PasswordHasher<User>();
        User Account(Guid tenant, UserRole role) {
            var user = new User { Id = Guid.NewGuid(), CompanyId = tenant, Email = Guid.NewGuid() + "@example.test",
                FullName = "Link test", IsActive = true, Role = role };
            user.PasswordHash = hasher.HashPassword(user, "Old-password-123");
            return user;
        }
        var outsider = Account(other, UserRole.Owner);
        var advisor = Account(company, UserRole.ServiceAdvisor);
        var secret = ClientTrackingService.GenerateToken();
        var request = new ServiceRequest { Id = Guid.NewGuid(), CompanyId = company, BranchId = branch, Number = 20,
            CustomerName = "Link test", CustomerPhone = "Test", VehicleMake = "Test", VehicleModel = "Test",
            Description = "Unchanged", Status = ServiceRequestStatus.AwaitingCustomer,
            ClientTokenHash = secret.Hash, ProposalType = ServiceProposalType.RemoteSolution };
        var proposal = new ServiceRequestEvent { CompanyId = company, ServiceRequestId = request.Id,
            Status = request.Status, ClientMessage = "Offer", Message = "Internal message", ProposalType = request.ProposalType };
        request.ProposalId = proposal.Id;
        request.Events.Add(proposal);
        request.Employees.Add(new ServiceRequestEmployee { CompanyId = company, ServiceRequestId = request.Id, EmployeeId = advisor.Id });
        var media = Guid.NewGuid();
        request.Media.Add(new ServiceRequestMedia { Id = media, CompanyId = company, ServiceRequestId = request.Id,
            ObjectKey = RequestPhotoStorage.RequestPhotoKey(company, request.Id, media, "jpg") });
        var secondBranch = new Branch { Id = Guid.NewGuid(), CompanyId = company, Name = "Second", Address = "Test" };
        var secondRequest = new ServiceRequest { Id = Guid.NewGuid(), CompanyId = company, BranchId = secondBranch.Id,
            Number = 21, CustomerName = "Other branch", CustomerPhone = "Test", VehicleMake = "Test", VehicleModel = "Test",
            Description = "Test", ClientTokenHash = null };
        db.AddRange(outsider, advisor, secondBranch, request, secondRequest);
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var staffPath = $"/api/requests/{request.Id}";
        var clientPath = $"/api/public/services/{company}/requests/{request.Id}";
        var secrets = new List<string> { secret.Token };

        async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body = null,
            string? cookie = null, string? token = null, bool csrf = true) {
            using var message = new HttpRequestMessage(method, path);
            if (body != null) message.Content = JsonContent.Create(body);
            if (cookie != null) message.Headers.Add("Cookie", cookie);
            if (token != null) message.Headers.Authorization = new("Bearer", token);
            if (csrf) message.Headers.Add("X-CRM-Request", "1");
            return await http.SendAsync(message);
        }
        async Task<string> Login(User user) {
            using var response = await Send(HttpMethod.Post, "/api/auth/login", new { email = user.Email, password = "Old-password-123" });
            Check(response.IsSuccessStatusCode, "test account authenticated");
            return response.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        }
        var foreignCookie = await Login(outsider);
        var advisorCookie = await Login(advisor);
        async Task<string> Version(Guid id) {
            using var response = await Send(HttpMethod.Get, $"/api/requests/{id}", cookie: owner);
            Check(response.IsSuccessStatusCode, "request details available");
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("clientLinkVersion").GetString()!;
        }
        async Task<string> Snapshot() {
            await using var connection = new NpgsqlConnection(db.Database.GetConnectionString());
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("""
                SELECT jsonb_build_object(
                    'request', to_jsonb(r) - 'ClientTokenHash',
                    'events', (SELECT jsonb_agg(to_jsonb(e) ORDER BY e."Id") FROM "ServiceRequestEvent" e WHERE e."CompanyId"=r."CompanyId" AND e."ServiceRequestId"=r."Id"),
                    'media', (SELECT jsonb_agg(to_jsonb(m) ORDER BY m."Id") FROM "ServiceRequestMedia" m WHERE m."CompanyId"=r."CompanyId" AND m."ServiceRequestId"=r."Id"),
                    'employees', (SELECT jsonb_agg(to_jsonb(a) ORDER BY a."EmployeeId") FROM "ServiceRequestEmployee" a WHERE a."CompanyId"=r."CompanyId" AND a."ServiceRequestId"=r."Id")
                )::text FROM "ServiceRequests" r WHERE r."CompanyId"=@company AND r."Id"=@id
                """, connection);
            command.Parameters.AddWithValue("company", company);
            command.Parameters.AddWithValue("id", request.Id);
            return (string)(await command.ExecuteScalarAsync())!;
        }
        var before = await Snapshot();
        var version = await Version(request.Id);
        using (var initial = await Send(HttpMethod.Get, clientPath, token: secret.Token))
            Check(initial.StatusCode == HttpStatusCode.OK, "initial link works");
        foreach (var (cookie, expected) in new[] { (foreignCookie, HttpStatusCode.NotFound), (technician, HttpStatusCode.Forbidden), (advisorCookie, HttpStatusCode.Forbidden) }) {
            using var denied = await Send(HttpMethod.Post, staffPath + "/client-link/reissue", new { version }, cookie);
            Check(denied.StatusCode == expected, "tenant and role access enforced");
        }
        using (var denied = await Send(HttpMethod.Post, staffPath + "/client-link/reissue", new { version }, token: secret.Token))
            Check(denied.StatusCode == HttpStatusCode.Unauthorized, "client cannot reissue");
        using (var denied = await Send(HttpMethod.Post, staffPath + "/client-link/reissue", new { version }, owner, csrf: false))
            Check(denied.StatusCode == HttpStatusCode.Forbidden, "CSRF still required");

        async Task<(string Token, string Version)> Reissue(string cookie, string stamp, string path) {
            using var response = await Send(HttpMethod.Post, path + "/client-link/reissue", new { version = stamp }, cookie);
            Check(response.StatusCode == HttpStatusCode.OK && response.Headers.CacheControl?.NoStore == true, "reissue succeeds without caching");
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var token = json.RootElement.GetProperty("token").GetString()!;
            secrets.Add(token);
            Check(token.Length == 43 && ClientTrackingService.TokenHash("Bearer " + token) != null, "canonical random token format");
            return (token, json.RootElement.GetProperty("version").GetString()!);
        }
        async Task Revoked(string token) {
            using var read = await Send(HttpMethod.Get, clientPath, token: token);
            using var reply = await Send(HttpMethod.Post, clientPath + "/proposal/respond", new { proposalId = proposal.Id, accepted = true }, token: token);
            Check(read.StatusCode == HttpStatusCode.NotFound && reply.StatusCode == HttpStatusCode.NotFound,
                "old token cannot read or respond");
        }
        var first = await Reissue(owner, version, staffPath);
        await Revoked(secret.Token);
        using (var read = await Send(HttpMethod.Get, clientPath, token: first.Token)) Check(read.IsSuccessStatusCode, "new link works");
        using (var stale = await Send(HttpMethod.Post, staffPath + "/client-link/reissue", new { version }, manager))
            Check(stale.StatusCode == HttpStatusCode.Conflict, "stale open card cannot overwrite new link");
        var second = await Reissue(manager, first.Version, staffPath);
        await Revoked(first.Token);

        // Both requests use the same stamp, so only one can succeed even if reads are serialized.
        var concurrent = await Task.WhenAll(Send(HttpMethod.Post, staffPath + "/client-link/reissue", new { version = second.Version }, owner),
            Send(HttpMethod.Post, staffPath + "/client-link/reissue", new { version = second.Version }, manager));
        try {
            Check(concurrent.Count(r => r.StatusCode == HttpStatusCode.OK) == 1
                && concurrent.Count(r => r.StatusCode == HttpStatusCode.Conflict) == 1, "concurrent reissue has one winner");
            using var json = JsonDocument.Parse(await concurrent.Single(r => r.IsSuccessStatusCode).Content.ReadAsStringAsync());
            var winner = json.RootElement.GetProperty("token").GetString()!;
            secrets.Add(winner);
            await Revoked(second.Token);
            using var read = await Send(HttpMethod.Get, clientPath, token: winner);
            Check(read.IsSuccessStatusCode, "concurrent winner works");
            var stored = await db.ServiceRequests.AsNoTracking().Where(r => r.CompanyId == company && r.Id == request.Id)
                .Select(r => r.ClientTokenHash).SingleAsync();
            Check(stored!.SequenceEqual(ClientTrackingService.TokenHash("Bearer " + winner)!), "database stores only the winning hash");
        } finally { foreach (var response in concurrent) response.Dispose(); }
        var branchLink = await Reissue(manager, await Version(secondRequest.Id), $"/api/requests/{secondRequest.Id}");
        using (var read = await Send(HttpMethod.Get, $"/api/public/services/{company}/requests/{secondRequest.Id}", token: branchLink.Token))
            Check(read.IsSuccessStatusCode, "existing tenant-wide branch access and legacy request without token supported");
        Check(before == await Snapshot(), "all request fields, photos, messages, assignments and history unchanged");
        return secrets;
    }
}
