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

    // Örnek: "Ankara", "Çankaya"; bulunamadıysa null
    public string? City { get; set; }
    public string? District { get; set; }

    // Soru kodu → seçenek kodu; metinler kategori listesindeki sorulardan bulunur
    public Dictionary<string, string> Answers { get; set; } = new();
    public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    // Göreli adresler; istemci kendi ReportService adresinin önüne ekler
    public List<string> ImageUrls { get; set; } = new();

    // Bu sorunu bildiren toplam kişi, kullanıcı dahil; ana ihbarda ve ona bağlı ihbarlarda aynı sayı
    public int ReportCount { get; set; } = 1;

    // Bu ihbar başka bir ihbara bağlıysa ana ihbarın kimliği; süreç ana ihbar üzerinden ilerler
    public Guid? DuplicateOfReportId { get; set; }

    // Yalnızca oluşturma yanıtında: ihbar mevcut bir ihbara bağlandıysa o ihbar
    public DuplicateOfDto? DuplicateOf { get; set; }

    // Bağlı ihbarda ana ihbarın önceliği; durumla aynı mantık
    public PriorityDto? Priority { get; set; }

    // Hangi kuruma yönlendirildi, üstlenen var mı. Bağlı ihbarda ana ihbarınki; RoutingService'e ulaşılamazsa null
    public RoutingDto? Routing { get; set; }

    // Kurum ek bilgi istediyse true; vatandaş yanıtlayana kadar "Ek bilgi bekleniyor" gösterilir. Durum (Status) değişmez
    public bool AwaitingInfo { get; set; }

    // Bu ihbara gelen ek bilgi talepleri ve yanıtları, eskiden yeniye
    public List<InfoRequestDto> InfoRequests { get; set; } = new();
}

public class PriorityDto
{
    public int Score { get; set; }

    // Critical, High, Medium, Low
    public string Level { get; set; } = "";

    // Acil, Yüksek, Orta, Düşük
    public string Label { get; set; } = "";

    // Örnek: ["Trafiği engelliyor", "Büyük hasar", "3 kişi bildirdi"]
    public List<string> Reasons { get; set; } = new();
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
