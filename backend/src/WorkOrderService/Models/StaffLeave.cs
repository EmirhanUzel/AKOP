namespace WorkOrderService.Models;

// Personelin izin/rapor kaydı; [StartsAt, EndsAt) aralığında kişi müsait sayılmaz.
// Ekibe değil kişiye bağlı: kişi ekip değiştirse de izni geçerli kalır
public class StaffLeave
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrganizationId { get; set; }
    public string UserId { get; set; } = "";

    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }

    // Örnek: "Yıllık izin", "Rapor"
    public string? Reason { get; set; }

    public string CreatedByUserId { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
