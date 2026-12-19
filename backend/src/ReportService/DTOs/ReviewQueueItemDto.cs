namespace ReportService.DTOs;

// İnceleme kuyruğundaki ihbar: havuz kartı + neden incelenmesi gerektiği
public class ReviewQueueItemDto : PoolReportDto
{
    // En az bir neden olur; örnek: [{ code: "AllRejected", label: "Tüm kurumlar reddetti" }]
    public List<ReviewReasonDto> Reasons { get; set; } = new();

    // Hangi kurumlara önerildi, durumları
    public RoutingDto? Routing { get; set; }

    // Son ek bilgi talebi ve yanıtı (varsa)
    public InfoRequestDto? LatestInfoRequest { get; set; }

    // Yakındaki aynı kategoriden başka ana ihbarlar; "Birleştir" için hedef önerisi
    public List<PossibleDuplicateDto> PossibleDuplicates { get; set; } = new();
}

public class ReviewReasonDto
{
    // Unrouted, AllRejected, AwaitingInfo, InfoAnswered, WaitingLong, PossibleDuplicate
    public string Code { get; set; } = "";
    public string Label { get; set; } = "";
}

public class PossibleDuplicateDto
{
    public Guid Id { get; set; }
    public int DistanceMeters { get; set; }
    public DateTime CreatedAt { get; set; }
}
