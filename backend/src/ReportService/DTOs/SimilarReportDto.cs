namespace ReportService.DTOs;

// Havuzdaki ana ihbara bağlı ihbar. Vatandaş kimliği dönmez
public class SimilarReportDto
{
    public Guid Id { get; set; }
    public string? Title { get; set; }

    // Vatandaşın gördüğü durum (ana ihbardan gelir)
    public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    // Ana ihbara uzaklık, metre (tam sayıya yuvarlı)
    public int DistanceMeters { get; set; }

    // Fotoğraflar arası en yüksek CLIP benzerliği (0–1, iki basamak); iki taraftan birinde fotoğraf vektörü yoksa null
    public double? Similarity { get; set; }
}
