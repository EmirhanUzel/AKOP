namespace ReportService.Geocoding;

public record GeoPlace(string City, string? District);

public interface IReverseGeocoder
{
    // Koordinatın il/ilçesi; bulunamazsa ya da servis yanıt vermezse null (ihbar yine kaydedilir)
    Task<GeoPlace?> ReverseAsync(double latitude, double longitude, CancellationToken cancellationToken = default);
}
