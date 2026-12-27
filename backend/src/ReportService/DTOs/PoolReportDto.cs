namespace ReportService.DTOs;

// Kurum havuzundaki ana ihbar. Vatandaş kimliği dönmez
public class PoolReportDto
{
    public Guid Id { get; set; }
    public string? Title { get; set; }
    public string Description { get; set; } = "";
    public string? CategoryCode { get; set; }
    public string? SubcategoryCode { get; set; }
    public string? City { get; set; }
    public string? District { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string? LocationDescription { get; set; }
    public Dictionary<string, string> Answers { get; set; } = new();
    public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    // Göreli adresler (/api/Reports/pool/{id}/images/{imageId}); ek bilgi yanıtıyla gelen fotoğraflar dahil
    public List<string> ImageUrls { get; set; } = new();

    // Vatandaştan ek bilgi istendi, yanıt bekleniyor
    public bool AwaitingInfo { get; set; }

    public PriorityDto Priority { get; set; } = new();

    // Bu ihbara bağlanmış benzer ihbar sayısı (reportCount - 1)
    public int DuplicateCount { get; set; }

    // Bu sorunu bildiren farklı vatandaş sayısı, ana ihbar dahil; aynı kişinin ihbarları bir kişi sayılır
    public int ReporterCount { get; set; } = 1;

    // Bu ihbara bağlı ihbarlar (eskiden yeniye); yalnızca havuzda dolu, inceleme kuyruğunda boş
    public List<SimilarReportDto> SimilarReports { get; set; } = new();
}
