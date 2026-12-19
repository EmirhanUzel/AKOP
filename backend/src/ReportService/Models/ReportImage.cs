namespace ReportService.Models;

public class ReportImage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportId { get; set; }
    public Report Report { get; set; } = null!;
    public string StorageKey { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }

    // Fotoğraf ek bilgi yanıtıyla geldiyse o talep; ihbarla birlikte gönderildiyse null
    public Guid? InfoRequestId { get; set; }

    // Fotoğrafın CLIP vektörü (512 sayı, normalize); benzer ihbar karşılaştırması için. Model yoksa null
    public float[]? Embedding { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
