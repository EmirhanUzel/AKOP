namespace WorkOrderService.Models;

// Ekipteki saha personeli. Kişi IdentityService'te; burada yalnızca kimliği, adı ve sahadaki durumu tutulur
public class TeamMember
{
    // Varsayılan kapasite: aynı anda en fazla 5 açık iş emri
    public const int DefaultMaxOpenWorkOrders = 5;

    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid TeamId { get; set; }
    public FieldTeam Team { get; set; } = null!;

    // Kurum tekrar tutulur: "bir kişi kurumda tek ekipte" kuralı veritabanında tek indeksle korunur
    public Guid OrganizationId { get; set; }

    public string UserId { get; set; } = "";
    public string Name { get; set; } = "";

    // Kapasite: aynı anda alabileceği en fazla açık iş emri (Created, Assigned, InProgress, OnHold)
    public int MaxOpenWorkOrders { get; set; } = DefaultMaxOpenWorkOrders;

    // Elle verilen durum (örnek: araç arızası, başka görevde). İzinler ayrıca StaffLeave'de, tarih aralığıyla
    public MemberStatus Status { get; set; } = MemberStatus.Available;
    public string? StatusNote { get; set; }

    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
}
