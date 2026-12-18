using Amazon.S3;
using Amazon.S3.Model;
using System.Net;

namespace CRMsystem.ExternalServices;

public sealed class RequestPhotoStorage(IAmazonS3 client, IConfiguration config)
{
    private readonly string bucket = config["R2:BucketName"]
        ?? throw new InvalidOperationException("R2:BucketName is required.");

    public Task<string> UploadAsync(Guid company, Guid request, Guid media, string extension, string contentType,
        Stream stream, CancellationToken ct)
        => PutAsync(RequestPhotoKey(company, request, media, extension), contentType, stream, ct);

    public static string RequestPhotoKey(Guid company, Guid request, Guid media, string extension) =>
        $"companies/{company}/requests/{request}/{media}.{extension}";

    public static bool IsRequestPhotoKey(Guid company, Guid? request, Guid media, string key)
    {
        var parts = key.Split('/');
        return parts.Length == 5 && parts[0] == "companies" && parts[2] == "requests"
            && Guid.TryParseExact(parts[1], "D", out var owner) && owner == company
            && Guid.TryParseExact(parts[3], "D", out var requestId) && requestId != Guid.Empty
            && (!request.HasValue || requestId == request.Value)
            && new[] { "jpg", "png", "webp", "heic", "avif", "gif", "tif", "bmp" }
                .Any(extension => parts[4] == $"{media}.{extension}");
    }

    public async Task<string> PutAsync(string key, string contentType, Stream stream, CancellationToken ct)
    {
        await client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = bucket, Key = key, InputStream = stream,
            ContentType = contentType,
            UseChunkEncoding = false, DisablePayloadSigning = true
        }, ct);
        return key;
    }

    public async Task DeleteAsync(string key, CancellationToken ct = default)
    {
        try { await client.DeleteObjectAsync(new DeleteObjectRequest { BucketName = bucket, Key = key }, ct); }
        catch (AmazonS3Exception error) when (IsMissingObject(error)) { }
    }

    public async Task<DateTimeOffset?> GetLastModifiedAsync(string key, CancellationToken ct)
    {
        try
        {
            var response = await client.GetObjectMetadataAsync(new GetObjectMetadataRequest { BucketName = bucket, Key = key }, ct);
            if (response.LastModified is not DateTime modified) throw new InvalidOperationException("R2 object metadata has no last-modified timestamp.");
            return new DateTimeOffset(modified.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(modified, DateTimeKind.Utc) : modified.ToUniversalTime());
        }
        catch (AmazonS3Exception error) when (IsMissingObject(error)) { return null; }
    }

    private static bool IsMissingObject(AmazonS3Exception error) =>
        error.StatusCode == HttpStatusCode.NotFound && error.ErrorCode is "NoSuchKey" or "NotFound";

    public Task<string> GetReadUrlAsync(string key, DateTimeOffset expiresAt) =>
        client.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = bucket, Key = key, Verb = HttpVerb.GET, Expires = expiresAt.UtcDateTime
        });
}
