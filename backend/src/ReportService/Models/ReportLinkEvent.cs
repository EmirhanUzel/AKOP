namespace ReportService.Models;

public enum ReportLinkAction
{
    // Kurum iki ihbarın aynı sorun olduğuna karar verdi
    Merged,

    // Kurum "benzer değil" dedi; ihbar gruptan ayrıldı
    Unlinked
}

// Elle birleştirme ve ayırma kaydı: kim, ne zaman, hangi gruptan hangisine
public class ReportLinkEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ReportId { get; set; }
    public ReportLinkAction Action { get; set; }

    // İşlemden önceki ve sonraki ana ihbar; ihbar kendisi ana ihbarsa null
    public Guid? FromRootId { get; set; }
    public Guid? ToRootId { get; set; }

    public string ByUserId { get; set; } = "";
    public Guid? ByOrganizationId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
