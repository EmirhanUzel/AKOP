using System.Globalization;
using System.Text;

namespace InstitutionService.Matching;

// İl/ilçe karşılaştırması: büyük/küçük harf ve Türkçe karakterden bağımsız ("çankaya" = "CANKAYA").
// Kurum adları elle girilir, ihbarın il/ilçesi Nominatim'den gelir; yazımlar birebir tutmayabilir
public static class PlaceName
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        var builder = new StringBuilder();

        foreach (var character in value.Trim().ToUpper(Turkish))
        {
            builder.Append(character switch
            {
                'Ç' => 'C',
                'Ğ' => 'G',
                'İ' => 'I',
                'Ö' => 'O',
                'Ş' => 'S',
                'Ü' => 'U',
                _ => character
            });
        }

        return builder.ToString();
    }
}
