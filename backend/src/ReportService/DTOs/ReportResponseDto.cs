namespace ReportService.DTOs;

public class ReportResponseDto
{
    public Guid Id { get; set; }
    public string? Title { get; set; }
    public string Description { get; set; } = "";
    public string? CategoryCode { get; set; }
    public string? SubcategoryCode { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string? LocationDescription { get; set; }

    // Soru kodu → seçenek kodu; metinler kategori listesindeki sorulardan bulunur
    public Dictionary<string, string> Answers { get; set; } = new();
    public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    // Göreli adresler; istemci kendi ReportService adresinin önüne ekler
    public List<string> ImageUrls { get; set; } = new();

    // Bu sorunu bildiren toplam kişi, kullanıcı dahil; ana ihbarda ve ona bağlı ihbarlarda aynı sayı
    public int ReportCount { get; set; } = 1;

    // Yalnızca oluşturma yanıtında: ihbar mevcut bir ihbara bağlandıysa o ihbar
    public DuplicateOfDto? DuplicateOf { get; set; }
}

// Başka bir vatandaşın ihbarı olabilir: onun yazdığı başlık, açıklama ve adres tarifi dönmez
public class DuplicateOfDto
{
    public Guid Id { get; set; }

    // Kategori ve alt kategori adı, örnek: "Yol hasarı · Çukur"
    public string Title { get; set; } = "";

    // Örnek: "Yaklaşık 12 m uzakta"
    public string LocationText { get; set; } = "";

    // Bu sorunu bildiren toplam kişi, yeni ihbar dahil
    public int ReportCount { get; set; }
}
