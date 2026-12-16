using ImageMagick;

namespace CRMsystem.Services;

public static class ImageValidation
{
    public static async Task<(string Extension, string ContentType)> ReadAsync(IFormFile photo, int maxBytes, string field, CancellationToken ct)
    {
        if (photo.Length == 0 || photo.Length > maxBytes)
            throw new RequestFieldException(field, "Недопустимый размер файла.");
        using var input = photo.OpenReadStream();
        try
        {
            using var image = new MagickImage();
            await image.PingAsync(input, ct);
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
    }
}
