using ImageMagick;

namespace CRMsystem.Services;

public sealed class ImageProcessingUnavailableException(Exception inner)
    : Exception("Image processing is unavailable.", inner);

public static class ImageValidation
{
    private static readonly SemaphoreSlim Readers = new(2);
    private static readonly Lazy<bool> ResourcesConfigured = new(() =>
    {
        ConfigureResourceLimits();
        return true;
    });

    private static void ConfigureResourceLimits()
    {
        ResourceLimits.Memory = 64UL * 1024 * 1024;
        ResourceLimits.Disk = 128UL * 1024 * 1024;
        ResourceLimits.MaxMemoryRequest = 64UL * 1024 * 1024;
        ResourceLimits.MaxProfileSize = 4UL * 1024 * 1024;
        ResourceLimits.Width = 16000;
        ResourceLimits.Height = 16000;
        ResourceLimits.ListLength = 32;
        ResourceLimits.Thread = 2;
    }

    public static async Task<(string Extension, string ContentType)> ReadAsync(IFormFile photo, int maxBytes, string field, CancellationToken ct)
    {
        if (photo.Length == 0 || photo.Length > maxBytes)
            throw new RequestFieldException(field, "Недопустимый размер файла.");
        using var input = photo.OpenReadStream();
        await Readers.WaitAsync(ct);
        try
        {
            // Native image dependencies must not prevent the HTTP server from starting.
            // Apply every limit once, before the first image is parsed; failures stay fail-closed.
            _ = ResourcesConfigured.Value;
            using var image = new MagickImage();
            await image.PingAsync(input, ct);
            if ((ulong)image.Width * image.Height > 40_000_000)
                throw new RequestFieldException(field, "Изображение превышает 40 мегапикселей.");
            return image.Format switch
            {
                MagickFormat.Jpeg => ("jpg", "image/jpeg"),
                MagickFormat.Png => ("png", "image/png"),
                MagickFormat.WebP => ("webp", "image/webp"),
                MagickFormat.Heic => ("heic", "image/heic"),
                MagickFormat.Avif => ("avif", "image/avif"),
                MagickFormat.Gif => ("gif", "image/gif"),
                MagickFormat.Tiff => ("tif", "image/tiff"),
                MagickFormat.Bmp => ("bmp", "image/bmp"),
                _ => throw new RequestFieldException(field, "Неподдерживаемый формат изображения.")
            };
        }
        catch (MagickException)
        {
            throw new RequestFieldException(field, "Не удалось прочитать изображение.");
        }
        catch (Exception error) when (error is DllNotFoundException or BadImageFormatException or TypeInitializationException)
        {
            throw new ImageProcessingUnavailableException(error);
        }
        finally { Readers.Release(); }
    }
}
