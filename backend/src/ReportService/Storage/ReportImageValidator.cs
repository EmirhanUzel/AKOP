using ReportService.Constants;

namespace ReportService.Storage;

// İhbar ve ek bilgi yanıtı fotoğrafları aynı kurallarla denetlenir; hiçbir dosya diske yazılmadan önce hepsi kontrol edilir
public static class ReportImageValidator
{
    public static async Task<List<ImageFormat>> ValidateAsync(List<IFormFile> files, int minCount, int maxCount)
    {
        if (files.Count < minCount || files.Count > maxCount)
        {
            throw new ArgumentException(minCount == 0
                ? $"En fazla {maxCount} fotoğraf eklenebilir."
                : $"İhbara {minCount} ile {maxCount} arasında fotoğraf eklenmelidir.");
        }

        var formats = new List<ImageFormat>();

        foreach (var file in files)
        {
            if (file.Length == 0 || file.Length > ReportImageLimits.MaxFileSizeBytes)
            {
                throw new ArgumentException("Her fotoğraf en fazla 10 MB olabilir.");
            }

            await using var stream = file.OpenReadStream();
            var format = await ImageFormatDetector.DetectAsync(stream);

            if (format == null)
            {
                throw new ArgumentException("Yalnızca JPEG, PNG veya WEBP fotoğraf yüklenebilir.");
            }

            if (!format.IsSupported)
            {
                throw new ArgumentException("HEIC fotoğraflar desteklenmiyor; fotoğrafı JPEG olarak gönderin.");
            }

            formats.Add(format);
        }

        return formats;
    }
}
