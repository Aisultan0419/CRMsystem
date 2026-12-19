using System.Security.Cryptography;
using CRMsystem.ExternalServices;
using CRMsystem.Models;
using CRMsystem.Repositories;
using Microsoft.AspNetCore.WebUtilities;

namespace CRMsystem.Services;

public sealed record ClientEvent(DateTimeOffset At, ServiceRequestStatus Status, string Message);
public sealed record ClientProposal(Guid Id, ServiceProposalType Type, string Message);
public sealed record ClientRequestView(string Company, BranchOption Branch, long Number, DateTimeOffset CreatedAt,
    string VehicleMake, string VehicleModel, string Description, ServiceRequestStatus Status,
    List<RequestPhoto> Photos, DateTimeOffset PhotosExpireAt, ClientProposal? Proposal, DateTimeOffset? Start,
    DateTimeOffset? End, string[] Employees, int? Bay, ClientEvent[] History);

public sealed class ClientTrackingService(ClientTrackingRepository repository, RequestWorkflowService workflow, RequestPhotoStorage storage)
{
    public static (string Token, byte[] Hash) GenerateToken()
    {
        var secret = RandomNumberGenerator.GetBytes(32);
        return (WebEncoders.Base64UrlEncode(secret), SHA256.HashData(secret));
    }

    // Public concurrency stamp, not a credential. Never expose the stored token hash.
    public static string LinkVersion(byte[]? hash) => WebEncoders.Base64UrlEncode(SHA256.HashData(hash ?? []));

    public static byte[]? TokenHash(string authorization)
    {
        if (!authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return null;
        var token = authorization[7..];
        if (token.Length != 43) return null;
        try
        {
            var bytes = WebEncoders.Base64UrlDecode(token);
            return bytes.Length == 32 && WebEncoders.Base64UrlEncode(bytes) == token ? SHA256.HashData(bytes) : null;
        }
        catch (FormatException) { return null; }
    }

    public async Task<ClientRequestView?> ReadAsync(Guid company, Guid id, byte[] hash, CancellationToken ct)
    {
        var result = await repository.ReadAsync(company, id, hash, ct);
        if (result is not {} row) return null;
        var r = row.Request;
        var expires = DateTimeOffset.UtcNow.AddMinutes(30);
        var photos = new List<RequestPhoto>();
        foreach (var media in r.Media.OrderBy(m => m.Id))
            photos.Add(new(media.Id, await storage.GetReadUrlAsync(media.ObjectKey, expires)));
        var offer = r.Events.FirstOrDefault(e => e.Id == r.ProposalId);
        return new(row.Company, new(r.Branch.Id, r.Branch.Name, r.Branch.Address, r.Branch.Phone),
            r.Number, r.CreatedAt, r.VehicleMake, r.VehicleModel, r.Description, r.Status, photos, expires,
            offer != null && r.ProposalType.HasValue ? new(offer.Id, r.ProposalType.Value, offer.ClientMessage!) : null,
            r.PlannedStartAt, r.PlannedEndAt, r.Employees.Select(e => e.Employee.FullName).Order().ToArray(), row.Bay,
            r.Events.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).Select(e => new ClientEvent(e.CreatedAt, e.Status, e.ClientMessage!)).ToArray());
    }

    public Task<bool> RespondAsync(Guid company, Guid id, byte[] hash, Guid offer, bool accepted, string? message, CancellationToken ct) =>
        workflow.ChangeAsync(company, id, async r =>
        {
            if (r.ClientTokenHash == null || !CryptographicOperations.FixedTimeEquals(hash, r.ClientTokenHash))
                throw new InvalidClientLinkException();
            if (r.ProposalId != offer) throw new WorkflowError("Предложение изменилось. Проверьте актуальные условия.", true);
            await workflow.Respond(r, null, offer, accepted, message, ct);
        }, ct, hash);
}

public sealed class InvalidClientLinkException : Exception { }
