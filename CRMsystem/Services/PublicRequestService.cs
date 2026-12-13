using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using System.ComponentModel.DataAnnotations;
using CRMsystem.ExternalServices;
using CRMsystem.Models;
using CRMsystem.Repositories;
using ImageMagick;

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
    PhotoLimits limits, ILogger<PublicRequestService> logger)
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
        {
            if (photo.Length == 0 || photo.Length > limits.MaxPhotoBytes)
                throw new RequestFieldException("photos", "Недопустимый размер файла.");
            using var input = photo.OpenReadStream();
            try
            {
                using var image = new MagickImage();
                await image.PingAsync(input, ct);
                formats.Add(image.Format switch
                {
                    MagickFormat.Jpeg => ("jpg", "image/jpeg"),
                    MagickFormat.Png => ("png", "image/png"),
                    MagickFormat.WebP => ("webp", "image/webp"),
                    MagickFormat.Heic => ("heic", "image/heic"),
                    MagickFormat.Avif => ("avif", "image/avif"),
                    MagickFormat.Gif => ("gif", "image/gif"),
                    MagickFormat.Tiff => ("tif", "image/tiff"),
                    MagickFormat.Bmp => ("bmp", "image/bmp"),
                    _ => throw new RequestFieldException("photos", "Неподдерживаемый формат изображения.")
                });
            }
            catch (MagickException)
            {
                throw new RequestFieldException("photos", "Не удалось прочитать изображение.");
            }
        }

        var secret = RandomNumberGenerator.GetBytes(32);
        var request = new ServiceRequest
        {
            ClientTokenHash = SHA256.HashData(secret),
            Id = Guid.NewGuid(), CompanyId = company, BranchId = form.BranchId,
            CustomerName = form.CustomerName.Trim(), CustomerPhone = form.CustomerPhone.Trim(),
            VehicleMake = form.VehicleMake.Trim(), VehicleModel = form.VehicleModel.Trim(),
            Description = form.Description.Trim()
        };
        try
        {
            for (var i = 0; i < form.Photos.Count; i++)
            {
                var id = Guid.NewGuid();
                using var stream = form.Photos[i].OpenReadStream();
                var key = await storage.UploadAsync(company, request.Id, id,
                    formats[i].Extension, formats[i].ContentType, stream, ct);
                request.Media.Add(new ServiceRequestMedia
                {
                    Id = id, CompanyId = company, ServiceRequestId = request.Id, ObjectKey = key
                });
            }
            await repository.SaveAsync(request, ct);
            return new(request.Id, request.Number, WebEncoders.Base64UrlEncode(secret));
        }
        catch
        {
            foreach (var media in request.Media)
            {
                try { await storage.DeleteAsync(media.ObjectKey); }
                catch { logger.LogError("Failed to clean up media {MediaId} for request {RequestId}", media.Id, request.Id); }
            }
            throw;
        }
    }
}
