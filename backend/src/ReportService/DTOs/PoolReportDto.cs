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

    // shortcut: fotoğraf ucu yalnızca vatandaşa açık; kurum erişimi gelene kadar boş
    public List<string> ImageUrls { get; set; } = new();

    public PriorityDto Priority { get; set; } = new();

    // Bu ihbara bağlanmış benzer ihbar sayısı (reportCount - 1)
    public int DuplicateCount { get; set; }

    // Zaman kalırsa: bağlama anındaki mesafe ve benzerlikle doldurulacak
    public List<object> SimilarReports { get; set; } = new();
}
