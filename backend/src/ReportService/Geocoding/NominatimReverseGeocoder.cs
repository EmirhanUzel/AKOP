using System.Globalization;
using System.Text.Json;

namespace ReportService.Geocoding;

// Kurumlar il/ilçeyle tanımlı, ihbarda ise yalnızca koordinat var: il/ilçe sunucuda koordinattan bulunur, istemciye güvenilmez.
// shortcut: ücretsiz Nominatim saniyede 1 istekle sınırlı ve ihbar oluşturmaya en çok 3 sn ekler.
// İleride ilçe sınırları PostGIS'e alınır (teknik tasarımdaki ResponsibilityArea)
public class NominatimReverseGeocoder : IReverseGeocoder
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<NominatimReverseGeocoder> _logger;

    public NominatimReverseGeocoder(HttpClient httpClient, ILogger<NominatimReverseGeocoder> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<GeoPlace?> ReverseAsync(double latitude, double longitude, CancellationToken cancellationToken = default)
    {
        var url = string.Create(CultureInfo.InvariantCulture,
            $"reverse?format=jsonv2&lat={latitude}&lon={longitude}&zoom=18&accept-language=tr");

        try
        {
            using var response = await _httpClient.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Nominatim {StatusCode} döndü; ihbar il/ilçesiz kaydedilecek.", (int)response.StatusCode);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            return Parse(document.RootElement);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning(exception, "Nominatim'e ulaşılamadı; ihbar il/ilçesiz kaydedilecek.");
            return null;
        }
    }

    // Türkiye'de il "province", ilçe "town" alanında geliyor (Ankara'da 3 noktayla doğrulandı: Çankaya, Keçiören, Etimesgut).
    // Diğer alanlar yedek: bazı noktalarda ilçe county ya da city_district olarak gelebiliyor
    public static GeoPlace? Parse(JsonElement root)
    {
        if (!root.TryGetProperty("address", out var address) || address.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var city = First(address, "province", "state", "city");

        if (city == null)
        {
            return null;
        }

        var district = First(address, "town", "county", "city_district", "district");

        // İl merkezi ilçesi olmayan noktalarda ilçe alanına ilin adı düşebiliyor; ilçe bilinmiyor sayılır
        if (district != null && string.Equals(district, city, StringComparison.CurrentCultureIgnoreCase))
        {
            district = null;
        }

        return new GeoPlace(city, district);
    }

    private static string? First(JsonElement address, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (address.TryGetProperty(key, out var value) &&
                value.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(value.GetString()))
            {
                return value.GetString()!.Trim();
            }
        }

        return null;
    }
}
