using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Data.Common;
using System.Text.Json;
using CRMsystem;
using CRMsystem.Data;
using CRMsystem.Models;
using CRMsystem.Repositories;
using CRMsystem.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

// Only the dedicated loopback test cluster is used. Never reads application connection strings.
internal static class SecurityChecks
{
    static void Check(bool passed, string name)
    {
        if (!passed) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    public static async Task Run(bool withoutNative = false)
    {
        var policy = new NewPasswordAttribute();
        Check(!policy.IsValid("password123456") && !policy.IsValid(new string('a', 12))
            && !policy.IsValid(new string(' ', 12)), "obvious passwords rejected");
        Check(policy.IsValid("Long passphrase for testing") && policy.IsValid(new string('a', 127) + "b")
            && !policy.IsValid(new string('a', 128) + "b"), "password boundaries and passphrases accepted");
        var httpContext = new DefaultHttpContext();
        Check(AuthCookie.CreateOptions(httpContext.Request, DateTime.UtcNow.AddHours(1), false).Secure,
            "production cookie is Secure even behind HTTP proxy hop");
        Check(!AuthCookie.CreateOptions(httpContext.Request, DateTime.UtcNow.AddHours(1), false, true).Secure,
            "development permits local HTTP cookie");
        const string admin = "Host=127.0.0.1;Port=55441;Database=postgres;Username=security_test;Timeout=3";
        var database = "security_check_" + Guid.NewGuid().ToString("N");
        await using var control = new NpgsqlConnection(admin);
        await control.OpenAsync();
        await using (var create = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", control)) await create.ExecuteNonQueryAsync();
        Process? server = null;
        try
        {
            var connection = new NpgsqlConnectionStringBuilder(admin) { Database = database }.ConnectionString;
            var options = new DbContextOptionsBuilder<CRMsystemDbContext>().UseNpgsql(connection).Options;
            await using var db = new CRMsystemDbContext(options);
            await db.Database.MigrateAsync();
            var hasher = new PasswordHasher<User>();
            var company = new Company { Id = Guid.NewGuid(), Name = "Security test", LastServiceRequestNumber = 1 };
            var other = new Company { Id = Guid.NewGuid(), Name = "Other tenant" };
            User Account(string email, UserRole role) {
                var u = new User { Id = Guid.NewGuid(), CompanyId = company.Id, Email = email, FullName = email, Role = role, IsActive = true };
                u.PasswordHash = hasher.HashPassword(u, "Old-password-123");
                return u;
            }
            var owner = Account("owner@example.test", UserRole.Owner);
            var manager = Account("manager@example.test", UserRole.Manager);
            var technician = Account("tech@example.test", UserRole.Technician);
            var branch = new Branch { Id = Guid.NewGuid(), CompanyId = company.Id, Name = "Test", Address = "Test" };
            var secret = RandomNumberGenerator.GetBytes(32);
            var request = new ServiceRequest { Id = Guid.NewGuid(), CompanyId = company.Id, BranchId = branch.Id,
                CustomerName = "Test", CustomerPhone = "Test", VehicleMake = "Test", VehicleModel = "Test", Description = "Test",
                Number = 1, Status = ServiceRequestStatus.AwaitingCustomer, ProposalId = Guid.NewGuid(),
                ProposalType = ServiceProposalType.RemoteSolution, ClientTokenHash = SHA256.HashData(secret) };
            db.AddRange(company, other, owner, manager, technician, branch, request);
            await db.SaveChangesAsync(); db.ChangeTracker.Clear();

            var assembly = Path.Combine(AppContext.BaseDirectory, "CRMsystem.dll");
            if (withoutNative) {
                var source = Path.GetDirectoryName(assembly)!;
                var copy = Path.GetFullPath(".tmp/security-hardening/no-native-" + Guid.NewGuid().ToString("N"));
                foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)) {
                    if (Path.GetFileName(file).StartsWith("Magick.Native", StringComparison.OrdinalIgnoreCase)) continue;
                    var target = Path.Combine(copy, Path.GetRelativePath(source, file));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(file, target);
                }
                assembly = Path.Combine(copy, "CRMsystem.dll");
            }
            var start = new ProcessStartInfo("dotnet") { WorkingDirectory = Path.GetFullPath("CRMsystem"),
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add(assembly);
            start.Environment["ASPNETCORE_URLS"] = "http://127.0.0.1:55442";
            start.Environment["ASPNETCORE_ENVIRONMENT"] = withoutNative ? "Production" : "Development";
            start.Environment["DOTNET_ENVIRONMENT"] = withoutNative ? "Production" : "Development";
            start.Environment["ConnectionStrings__CRMsystem"] = connection;
            start.Environment["ConnectionStrings_CRMsystem"] = connection;
            start.Environment["Jwt_Issuer"] = "security-test";
            start.Environment["Jwt_Audience"] = "security-test";
            start.Environment["Jwt_Secret"] = new string('t', 40);
            start.Environment["PASSWORD_RESET_HMAC_SECRET"] = new string('r', 40);
            start.Environment["ACCESS_KEY_ID"] = "test"; start.Environment["SECRET_ACCESS_KEY"] = "test";
            start.Environment["Frontend__Origin"] = "http://127.0.0.1:55443";
            start.Environment["Authentication__CrossSiteCookie"] = "false";
            start.Environment["PhotoCleanup__Enabled"] = "false"; // Covered by the isolated photo-cleanup test mode.
            start.Environment["Logging__EventLog__LogLevel__Default"] = "None";
            foreach (var key in new[] { "EMAIL_ADDRESS", "GMAIL_CLIENT_ID", "GMAIL_CLIENT_SECRET", "GMAIL_REFRESH_TOKEN" })
                start.Environment[key] = "";
            server = Process.Start(start)!;
            var stdout = server.StandardOutput.ReadToEndAsync();
            var stderr = server.StandardError.ReadToEndAsync();
            using var http = new HttpClient(new HttpClientHandler { UseCookies = false }) {
                BaseAddress = new Uri("http://127.0.0.1:55442"), Timeout = TimeSpan.FromSeconds(5) };
            var ready = false;
            string lastPing = "unreachable";
            for (var i = 0; i < 80; i++) {
                if (server.HasExited) throw new Exception("Test server exited: " + await stderr);
                try { using var ping = await http.GetAsync("/api/auth/me"); lastPing = ping.StatusCode.ToString(); if (ping.StatusCode == HttpStatusCode.Unauthorized) { ready = true; break; } }
                catch (HttpRequestException e) { lastPing = e.Message; }
                await Task.Delay(100);
            }
            if (!ready) {
                server.Kill(entireProcessTree: true); await server.WaitForExitAsync();
                var output = await stdout + "\n" + await stderr;
                throw new Exception("Test API failed: " + lastPing + "\n" + output[^Math.Min(output.Length, 6000)..]);
            }
            Check(ready, "isolated test API started");
            async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body = null, string? cookie = null, bool csrf = true, string? bearer = null, string? origin = null) {
                using var message = new HttpRequestMessage(method, path);
                if (body != null) message.Content = JsonContent.Create(body);
                if (csrf) message.Headers.Add("X-CRM-Request", "1");
                if (cookie != null) message.Headers.Add("Cookie", cookie);
                if (bearer != null) message.Headers.Authorization = new("Bearer", bearer);
                if (origin != null) message.Headers.Add("Origin", origin);
                return await http.SendAsync(message);
            }
            async Task<string> Login(string email) {
                using var response = await Send(HttpMethod.Post, "/api/auth/login", new { email, password = "Old-password-123" });
                Check(response.StatusCode == HttpStatusCode.OK, "login " + email);
                return response.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
            }
            if (withoutNative) {
                var path = $"/api/public/services/{company.Id}";
                using (var form = await http.GetAsync(path)) {
                    using var json = JsonDocument.Parse(await form.Content.ReadAsStringAsync());
                    Check(form.StatusCode == HttpStatusCode.OK && json.RootElement.GetProperty("branches").GetArrayLength() == 1,
                        "public form loads without native image library in Production");
                }
                MultipartFormDataContent Form() {
                    var form = new MultipartFormDataContent();
                    foreach (var field in new Dictionary<string, string> { ["branchId"] = branch.Id.ToString(),
                        ["customerName"] = "Test", ["customerPhone"] = "Test", ["vehicleMake"] = "Test",
                        ["vehicleModel"] = "Test", ["description"] = "Test" }) form.Add(new StringContent(field.Value), field.Key);
                    return form;
                }
                using (var form = Form()) {
                    using var created = await http.PostAsync(path + "/requests", form);
                    Check(created.StatusCode == HttpStatusCode.Created, "request without photos succeeds without native library");
                }
                using (var form = Form()) {
                    var file = new ByteArrayContent(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aZ1sAAAAASUVORK5CYII="));
                    file.Headers.ContentType = new("image/png"); form.Add(file, "photos", "test.png");
                    using var failed = await http.PostAsync(path + "/requests", form);
                    Check(failed.StatusCode == HttpStatusCode.ServiceUnavailable, "image upload fails closed with 503 when native library missing");
                }
                using (var alive = await http.GetAsync(path)) Check(alive.IsSuccessStatusCode, "API stays alive after image initialization failure");
                return;
            }
            using (var csrf = await Send(HttpMethod.Post, "/api/auth/login", new { email = owner.Email, password = "Old-password-123" }, csrf: false))
                Check(csrf.StatusCode == HttpStatusCode.Forbidden, "login CSRF rejected");
            using (var legacy = await Send(HttpMethod.Post, "/api/auth/login", new { email = owner.Email, password = "Old-password-123" },
                csrf: false, origin: "http://127.0.0.1:55443"))
                Check(legacy.StatusCode == HttpStatusCode.OK, "trusted legacy frontend can log in without marker");
            using (var wrongPassword = await Send(HttpMethod.Post, "/api/auth/login", new { email = owner.Email, password = "wrong" },
                csrf: false, origin: "http://127.0.0.1:55443"))
                Check(wrongPassword.StatusCode == HttpStatusCode.Unauthorized, "trusted origin still requires correct credentials");
            using (var sameOrigin = await Send(HttpMethod.Post, "/api/auth/login", new { email = owner.Email, password = "Old-password-123" },
                csrf: false, origin: "http://127.0.0.1:55442"))
                Check(sameOrigin.StatusCode == HttpStatusCode.OK, "same-origin frontend can log in without marker");
            foreach (var rejectedOrigin in new[] { "https://hostile.invalid", "null", "http://127.0.0.1:55444" })
            foreach (var marker in new[] { false, true }) {
                using var blocked = await Send(HttpMethod.Post, "/api/auth/login", new { email = owner.Email, password = "Old-password-123" },
                    csrf: marker, origin: rejectedOrigin);
                Check(blocked.StatusCode == HttpStatusCode.Forbidden, $"untrusted origin blocked, marker={marker}, origin={rejectedOrigin}");
            }
            var ownerCookie = await Login(owner.Email);
            var managerCookie = await Login(manager.Email);
            var techCookie = await Login(technician.Email);
            var clientLinkSecrets = await ClientLinkChecks.Run(db, http, company.Id, other.Id, branch.Id,
                ownerCookie, managerCookie, techCookie);
            using (var manifest = await Send(HttpMethod.Get, $"/api/public/services/{company.Id}/client.webmanifest", csrf: false)) {
                Check(manifest.IsSuccessStatusCode && manifest.Content.Headers.ContentType?.MediaType == "application/manifest+json"
                    && manifest.Headers.CacheControl?.NoStore == true, "public install manifest available without authentication or caching");
                using var json = JsonDocument.Parse(await manifest.Content.ReadAsStringAsync());
                Check(json.RootElement.GetProperty("id").GetString() == "http://127.0.0.1:55443/client/"
                    && json.RootElement.GetProperty("scope").GetString() == "http://127.0.0.1:55443/client/"
                    && json.RootElement.GetProperty("start_url").GetString() == $"http://127.0.0.1:55443/client/?service={company.Id}",
                    "install context uses only public company ID and keeps client PWA identity");
            }
            using (var missing = await Send(HttpMethod.Get, $"/api/public/services/{Guid.NewGuid()}/client.webmanifest", csrf: false))
                Check(missing.StatusCode == HttpStatusCode.NotFound, "unknown service has no install manifest");
            using (var csrf = await Send(HttpMethod.Post, $"/api/requests/{request.Id}/review", cookie: ownerCookie, csrf: false))
                Check(csrf.StatusCode == HttpStatusCode.Forbidden, "bodyless action CSRF rejected");
            using (var legacyAction = await Send(HttpMethod.Post, $"/api/requests/{request.Id}/review", cookie: ownerCookie,
                csrf: false, origin: "http://127.0.0.1:55443"))
                Check(legacyAction.StatusCode == HttpStatusCode.NoContent, "trusted legacy frontend can perform bodyless action");
            using (var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/auth/login")) {
                preflight.Headers.Add("Origin", "https://hostile.invalid");
                preflight.Headers.Add("Access-Control-Request-Method", "POST");
                preflight.Headers.Add("Access-Control-Request-Headers", "X-CRM-Request");
                using var response = await http.SendAsync(preflight);
                Check(!response.Headers.Contains("Access-Control-Allow-Origin"), "hostile preflight not allowed");
            }
            using (var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/auth/login")) {
                preflight.Headers.Add("Origin", "http://127.0.0.1:55443");
                preflight.Headers.Add("Access-Control-Request-Method", "POST");
                preflight.Headers.Add("Access-Control-Request-Headers", "X-CRM-Request");
                using var response = await http.SendAsync(preflight);
                Check(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins)
                    && origins.Single() == "http://127.0.0.1:55443", "configured frontend preflight allowed");
            }
            using (var weak = await Send(HttpMethod.Post, "/api/employees", new { fullName = "Test", email = "new@example.test", password = "short", role = "Technician" }, ownerCookie))
                Check(weak.StatusCode == HttpStatusCode.BadRequest, "weak employee password rejected");
            using (var weak = await Send(HttpMethod.Post, "/api/profile/password", new { currentPassword = "Old-password-123", newPassword = "short", confirmPassword = "short" }, techCookie))
                Check(weak.StatusCode == HttpStatusCode.BadRequest, "weak profile password rejected");
            using (var weak = await Send(HttpMethod.Post, "/api/auth/password-recovery/reset", new { email = technician.Email, code = "123456", password = "short" }))
                Check(weak.StatusCode == HttpStatusCode.BadRequest, "weak recovery password rejected");

            using (var changed = await Send(HttpMethod.Put, $"/api/employees/{manager.Id}", new { fullName = "Manager", email = manager.Email, role = "Technician" }, ownerCookie))
                Check(changed.StatusCode == HttpStatusCode.OK, "role changed");
            using (var old = await Send(HttpMethod.Get, "/api/employees", cookie: managerCookie))
                Check(old.StatusCode == HttpStatusCode.Unauthorized, "old role JWT revoked");

            await db.Users.Where(u => u.CompanyId == company.Id && u.Id == technician.Id).ExecuteUpdateAsync(s => s
                .SetProperty(u => u.ResetHash, "test-reset").SetProperty(u => u.ResetExpiresAt, DateTime.UtcNow.AddMinutes(10)));
            using (var changed = await Send(HttpMethod.Post, "/api/profile/password", new { currentPassword = "Old-password-123", newPassword = "New-password-456", confirmPassword = "New-password-456" }, techCookie))
                Check(changed.StatusCode == HttpStatusCode.NoContent, "profile password changed");
            using (var old = await Send(HttpMethod.Get, "/api/profile", cookie: techCookie))
                Check(old.StatusCode == HttpStatusCode.Unauthorized, "other old session revoked after password change");
            var userAfterPassword = await db.Users.AsNoTracking().SingleAsync(u => u.Id == technician.Id);
            Check(userAfterPassword.ResetHash == null && userAfterPassword.ResetExpiresAt == null && userAfterPassword.SessionVersion == 1,
                "password change clears reset code and increments session version");

            using (var oldOffer = await Send(HttpMethod.Post, $"/api/requests/{request.Id}/proposal/respond", new { proposalId = Guid.NewGuid(), accepted = true }, ownerCookie))
                Check(oldOffer.StatusCode == HttpStatusCode.Conflict, "stale staff proposal rejected");
            using (var view = await Send(HttpMethod.Get, $"/api/requests/{request.Id}/workflow", cookie: ownerCookie)) {
                using var json = JsonDocument.Parse(await view.Content.ReadAsStringAsync());
                Check(view.StatusCode == HttpStatusCode.OK && json.RootElement.GetProperty("proposalId").GetGuid() == request.ProposalId,
                    "workflow supplies proposal id to frontend");
            }
            // Hold the real row locked: a wrong secret must still return immediately.
            await using (var lockDb = new CRMsystemDbContext(options)) {
                await using var tx = await lockDb.Database.BeginTransactionAsync();
                await lockDb.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ServiceRequests\" WHERE \"CompanyId\"={company.Id} AND \"Id\"={request.Id} FOR UPDATE");
                using var invalid = await Send(HttpMethod.Post, $"/api/public/services/{company.Id}/requests/{request.Id}/proposal/respond",
                    new { proposalId = request.ProposalId, accepted = true }, bearer: Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(new byte[32]));
                Check(invalid.StatusCode == HttpStatusCode.NotFound, "invalid client token does not wait for request lock");
                await tx.RollbackAsync();
            }
            using (var foreign = await Send(HttpMethod.Post, $"/api/public/services/{other.Id}/requests/{request.Id}/proposal/respond",
                new { proposalId = request.ProposalId, accepted = true }, bearer: Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(secret)))
                Check(foreign.StatusCode == HttpStatusCode.NotFound, "client token cannot cross tenant");
            using (var correct = await Send(HttpMethod.Post, $"/api/requests/{request.Id}/proposal/respond", new { proposalId = request.ProposalId, accepted = true }, ownerCookie))
                Check(correct.StatusCode == HttpStatusCode.NoContent, "current staff proposal accepted");

            var users = new UserRepository(db);
            Check(await users.DeactivateEmployeeAsync(company.Id, manager.Id, [UserRole.Technician], default), "deactivate employee");
            Check(await users.ActivateEmployeeAsync(company.Id, manager.Id, [UserRole.Technician], default), "reactivate employee");
            Check((await db.Users.AsNoTracking().SingleAsync(u => u.Id == manager.Id)).SessionVersion == 2,
                "deactivation permanently invalidates old session version");
            Check(await users.UpdateEmployeeAsync(other.Id, manager.Id, [UserRole.Technician], "Changed", manager.Email, UserRole.Technician, default)
                == EmployeeUpdateStatus.NotFound, "employee update is tenant scoped");

            var raceOptions = new DbContextOptionsBuilder<CRMsystemDbContext>().UseNpgsql(connection)
                .AddInterceptors(new AfterUserRead(async () => {
                    await using var concurrent = new CRMsystemDbContext(options);
                    Check(await new UserRepository(concurrent).UpdateEmployeeAsync(company.Id, manager.Id,
                        [UserRole.Technician], "Promoted", manager.Email, UserRole.Manager, default) == EmployeeUpdateStatus.Updated,
                        "concurrent owner promotion committed");
                })).Options;
            await using (var stale = new CRMsystemDbContext(raceOptions)) {
                Check(await new UserRepository(stale).UpdateEmployeeAsync(company.Id, manager.Id, [UserRole.Technician],
                    "Stale edit", "attacker@example.test", UserRole.Technician, default) == EmployeeUpdateStatus.NotFound,
                    "stale manager edit rejected after concurrent promotion");
            }
            var afterRace = await db.Users.AsNoTracking().SingleAsync(u => u.Id == manager.Id);
            Check(afterRace.Role == UserRole.Manager && afterRace.Email == manager.Email,
                "concurrent promotion cannot redirect account email");

            using (var image = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'></svg>"))) {
                try { await ImageValidation.ReadAsync(new FormFile(image, 0, image.Length, "photos", "fake.jpg"), 1024, "photos", default);
                    throw new Exception("Spoofed image accepted"); }
                catch (RequestFieldException) { Console.WriteLine("PASS spoofed image rejected"); }
            }
            using (var image = new MemoryStream(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aZ1sAAAAASUVORK5CYII="))) {
                var format = await ImageValidation.ReadAsync(new FormFile(image, 0, image.Length, "photos", "test.png"), 1024, "photos", default);
                Check(format.Extension == "png" && format.ContentType == "image/png", "valid PNG accepted with lazy native initialization");
            }
            HttpStatusCode last = default;
            for (var i = 0; i < 12; i++) {
                using var failed = await Send(HttpMethod.Post, "/api/auth/login", new { email = "missing@example.test", password = "wrong" });
                last = failed.StatusCode;
            }
            Check(last == HttpStatusCode.TooManyRequests, "login attempts rate limited");
            using (var response = await Send(HttpMethod.Get, "/api/profile", cookie: ownerCookie))
                Check(response.Headers.CacheControl?.NoStore == true && response.Headers.GetValues("X-Frame-Options").Single() == "DENY",
                    "API responses have no-store and frame protection");
            server.Kill(entireProcessTree: true);
            await server.WaitForExitAsync();
            var logs = await stdout + await stderr;
            Check(!clientLinkSecrets.Any(secretValue => logs.Contains(secretValue, StringComparison.Ordinal)),
                "client link secrets never appear in API logs");
        }
        finally
        {
            if (server is { HasExited: false }) { server.Kill(entireProcessTree: true); await server.WaitForExitAsync(); }
            server?.Dispose();
            NpgsqlConnection.ClearAllPools();
            await using var drop = new NpgsqlCommand($"DROP DATABASE \"{database}\" WITH (FORCE)", control);
            await drop.ExecuteNonQueryAsync();
        }
    }

    private sealed class AfterUserRead(Func<Task> callback) : DbCommandInterceptor
    {
        private bool fired;
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (!fired && command.CommandText.Contains("FROM \"Users\"")) {
                fired = true;
                await callback();
            }
            return result;
        }
    }
}
