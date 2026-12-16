using Amazon.S3;
using Amazon.S3.Model;

namespace CRMsystem.ExternalServices;

public sealed class RequestPhotoStorage(IAmazonS3 client, IConfiguration config)
{
    private readonly string bucket = config["R2:BucketName"]
        ?? throw new InvalidOperationException("R2:BucketName is required.");

    public Task<string> UploadAsync(Guid company, Guid request, Guid media, string extension, string contentType,
        Stream stream, CancellationToken ct)
        => PutAsync($"companies/{company}/requests/{request}/{media}.{extension}", contentType, stream, ct);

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

    public Task DeleteAsync(string key) => client.DeleteObjectAsync(bucket, key);

    public Task<string> GetReadUrlAsync(string key, DateTimeOffset expiresAt) =>
        client.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = bucket, Key = key, Verb = HttpVerb.GET, Expires = expiresAt.UtcDateTime
        });
}
