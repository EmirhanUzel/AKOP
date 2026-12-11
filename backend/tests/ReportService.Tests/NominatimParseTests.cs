using System.Text.Json;

using ReportService.Geocoding;

namespace ReportService.Tests;

// Nominatim reverse yanıtlarının address kısmı (11 Aralık'ta alınan gerçek yanıtlardan kısaltıldı)
public class NominatimParseTests
{
    private static GeoPlace? Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return NominatimReverseGeocoder.Parse(document.RootElement);
    }

    [Theory]
    [InlineData("""{"address":{"suburb":"Devlet Mahallesi","town":"Çankaya","city":"Ankara","province":"Ankara"}}""", "Ankara", "Çankaya")]
    [InlineData("""{"address":{"suburb":"Tepebaşı Mahallesi","town":"Keçiören","province":"Ankara"}}""", "Ankara", "Keçiören")]
    [InlineData("""{"address":{"suburb":"Bahçekapı Mahallesi","town":"Etimesgut","province":"Ankara"}}""", "Ankara", "Etimesgut")]
    [InlineData("""{"address":{"suburb":"Konak Mahallesi","town":"Konak","city":"İzmir","province":"İzmir"}}""", "İzmir", "Konak")]
    public void TurkishAddress_ProvinceAndTown(string json, string city, string district)
    {
        Assert.Equal(new GeoPlace(city, district), Parse(json));
    }

    [Fact]
    public void DistrictFallsBackToCounty()
    {
        Assert.Equal(new GeoPlace("Ankara", "Gölbaşı"), Parse("""{"address":{"county":"Gölbaşı","province":"Ankara"}}"""));
    }

    [Fact]
    public void DistrictSameAsCity_IsUnknown()
    {
        Assert.Equal(new GeoPlace("Ankara", null), Parse("""{"address":{"city":"Ankara","province":"Ankara"}}"""));
    }

    [Theory]
    [InlineData("""{"error":"Unable to geocode"}""")]
    [InlineData("""{"address":{"suburb":"Bir Mahalle"}}""")]
    [InlineData("""{"address":"bozuk"}""")]
    public void NoCity_ReturnsNull(string json)
    {
        Assert.Null(Parse(json));
    }
}
