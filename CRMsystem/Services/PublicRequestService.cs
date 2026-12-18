using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using System.ComponentModel.DataAnnotations;
using CRMsystem.ExternalServices;
using CRMsystem.Models;
using CRMsystem.Repositories;

namespace CRMsystem.Services;

public sealed class RequestForm
{
    public Guid BranchId { get; set; }
    [Required, StringLength(200)] public string CustomerName { get; set; } = "";
    [Required, StringLength(60)] public string CustomerPhone { get; set; } = "";
    [Required, StringLength(200)] public string VehicleMake { get; set; } = "";
    [Required, StringLength(200)] public string VehicleModel { get; set; } = "";
    [Required, StringLength(5000)] public string Description { get; set; } = "";
    public List<IFormFile> Photos { get; set; } = [];
}

public sealed record PhotoLimits(int MaxPhotos, int MaxPhotoBytes);
public sealed record CreatedRequest(Guid Id, long Number, string Token);
public sealed class RequestFieldException(string fieldName, string message) : Exception(message)
{
    public string Field => fieldName;
}

public sealed class PublicRequestService(PublicRequestRepository repository, RequestPhotoStorage storage,
    PhotoLimits limits, ILogger<PublicRequestService> logger, TimeProvider? timeProvider = null)
{
    public Task<PublicService?> GetAsync(Guid company, CancellationToken ct) => repository.GetAsync(company, ct);

    public async Task<CreatedRequest> CreateAsync(Guid company, RequestForm form, CancellationToken ct)
    {
        if (!await repository.IsActiveAsync(company, form.BranchId, ct))
            throw new RequestFieldException("branchId", "Выберите действующий филиал.");
        if (form.Photos.Count > limits.MaxPhotos)
            throw new RequestFieldException("photos", $"Максимум фотографий: {limits.MaxPhotos}.");

        var formats = new List<(string Extension, string ContentType)>();
        foreach (var photo in form.Photos)
            formats.Add(await ImageValidation.ReadAsync(photo, limits.MaxPhotoBytes, "photos", ct));

        var secret = RandomNumberGenerator.GetBytes(32);
        var request = new ServiceRequest
        {
            ClientTokenHash = SHA256.HashData(secret),
            Id = Guid.NewGuid(), CompanyId = company, BranchId = form.BranchId,
            CustomerName = form.CustomerName.Trim(), CustomerPhone = form.CustomerPhone.Trim(),
            VehicleMake = form.VehicleMake.Trim(), VehicleModel = form.VehicleModel.Trim(),
            Description = form.Description.Trim()
        };
        for (var i = 0; i < form.Photos.Count; i++)
        {
            var id = Guid.NewGuid();
            request.Media.Add(new ServiceRequestMedia
            {
                Id = id, CompanyId = company, CreatedAt = (timeProvider ?? TimeProvider.System).GetUtcNow(),
                ObjectKey = RequestPhotoStorage.RequestPhotoKey(company, request.Id, id, formats[i].Extension)
            });
        }
        // Commit ownership before PUT. A crash at any later point leaves a discoverable pending row.
        await repository.ReservePhotosAsync(request.Media, ct);
        try
        {
            await repository.SaveAsync(request, async () =>
            {
                var media = request.Media.ToArray();
                for (var i = 0; i < media.Length; i++)
                {
                    using var stream = form.Photos[i].OpenReadStream();
                    await storage.PutAsync(media[i].ObjectKey, formats[i].ContentType, stream, ct);
                }
            }, ct);
            return new(request.Id, request.Number, WebEncoders.Base64UrlEncode(secret));
        }
        catch
        {
            foreach (var media in request.Media)
            {
                if (ct.IsCancellationRequested) break; // Durable reservations are retried by the worker.
                try { await repository.DiscardPhotoAsync(company, media.Id, m => storage.DeleteAsync(m.ObjectKey, ct), ct); }
                catch (Exception error) { logger.LogError(error, "Failed to clean up media {MediaId} for company {CompanyId} request {RequestId}; pending record retained", media.Id, company, request.Id); }
            }
            throw;
        }
    }
}
