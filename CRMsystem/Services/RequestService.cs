using CRMsystem.ExternalServices;
using CRMsystem.Models;
using CRMsystem.Repositories;

namespace CRMsystem.Services;

public sealed record RequestBranch(Guid Id, string Name);
public sealed record RequestSummary(Guid Id, long Number, string CustomerName, string CustomerPhone,
    string VehicleMake, string VehicleModel, RequestBranch Branch, ServiceRequestStatus Status, DateTimeOffset CreatedAt);
public sealed record RequestsPage(List<RequestSummary> Items, int Page, int PageSize, int TotalCount, int TotalPages);
public sealed record RequestPhoto(Guid Id, string Url);
public sealed record RequestDetails(Guid Id, long Number, string CustomerName, string CustomerPhone,
    string VehicleMake, string VehicleModel, string Description, RequestBranch Branch,
    string BranchAddress, string? BranchPhone, ServiceRequestStatus Status, DateTimeOffset CreatedAt,
    List<RequestPhoto> Photos, DateTimeOffset PhotosExpireAt, string ClientLinkVersion);

public sealed record ReissuedClientLink(string Token, string Version);

public sealed class RequestService(RequestRepository requests, RequestPhotoStorage photos)
{
    public async Task<RequestsPage> ListAsync(Guid companyId, string? search, ServiceRequestStatus? status,
        Guid? branchId, int page, int pageSize, CancellationToken ct)
    {
        var (items, totalCount) = await requests.ListAsync(companyId, search?.Trim(), status, branchId, page, pageSize, ct);
        return new(items, page, pageSize, totalCount, (int)(((long)totalCount + pageSize - 1) / pageSize));
    }

    public Task<List<RequestBranch>> BranchesAsync(Guid companyId, CancellationToken ct) =>
        requests.BranchesAsync(companyId, ct);

    public async Task<ReissuedClientLink?> ReissueClientLinkAsync(Guid companyId, Guid id, string version, CancellationToken ct)
    {
        var request = await requests.GetAsync(companyId, id, ct);
        if (request is null) return null;
        if (ClientTrackingService.LinkVersion(request.ClientTokenHash) != version)
            throw new WorkflowError("Ссылка уже перевыпущена другим сотрудником. Обновите заявку перед повторной попыткой.", true);
        var secret = ClientTrackingService.GenerateToken();
        if (!await requests.ReplaceClientTokenAsync(companyId, id, request.BranchId, request.ClientTokenHash, secret.Hash, ct))
            throw new WorkflowError("Заявка или ссылка изменились. Обновите заявку перед повторной попыткой.", true);
        return new(secret.Token, ClientTrackingService.LinkVersion(secret.Hash));
    }

    public async Task<RequestDetails?> GetAsync(Guid companyId, Guid id, CancellationToken ct)
    {
        var request = await requests.GetAsync(companyId, id, ct);
        if (request is null) return null;
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(30);
        var urls = new List<RequestPhoto>();
        foreach (var photo in request.Media)
        {
            ct.ThrowIfCancellationRequested();
            urls.Add(new(photo.Id, await photos.GetReadUrlAsync(photo.ObjectKey, expiresAt)));
        }
        return new(request.Id, request.Number, request.CustomerName, request.CustomerPhone, request.VehicleMake,
            request.VehicleModel, request.Description, new(request.Branch.Id, request.Branch.Name),
            request.Branch.Address, request.Branch.Phone, request.Status, request.CreatedAt, urls, expiresAt,
            ClientTrackingService.LinkVersion(request.ClientTokenHash));
    }
}
