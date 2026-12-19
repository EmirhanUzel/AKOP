namespace ReportService.Models;

// Kurumun vatandaştan ek bilgi istemesi. Aynı ihbarda aynı anda yalnızca bir açık (yanıtlanmamış) talep olur
public class ReportInfoRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportId { get; set; }

    // Kurum çalışanının vatandaşa sorusu; vatandaşa olduğu gibi gösterilir
    public string Question { get; set; } = "";

    public string RequestedByUserId { get; set; } = "";
    public Guid OrganizationId { get; set; }

    // Vatandaşa "Çankaya Belediyesi ek bilgi istedi" diye gösterilir; kurum adı sonradan değişse de talep anındaki ad kalır
    public string OrganizationName { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Vatandaşın yanıtı; null ise talep açık
    public string? Answer { get; set; }
    public DateTime? AnsweredAt { get; set; }
}
