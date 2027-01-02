namespace WorkOrderService.Models;

// Birimin saha ekibi (örnek: Fen İşleri / "Asfalt Ekibi 1"). Birim hesabı açar ve yönetir
public class FieldTeam
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // Ekibin kurumu ve birimi (InstitutionService); birim hesabı yalnızca kendi biriminin ekiplerini görür
    public Guid OrganizationId { get; set; }
    public Guid DepartmentId { get; set; }

    public string Name { get; set; } = "";

    // Ekip lideri (üyelerden biri, IdentityService kullanıcı kimliği); yoksa null
    public string? LeaderUserId { get; set; }

    // Çalışma saati (Türkiye saati): hangi günler ve hangi saatler arası. Günler bit olarak: Pazartesi 1, Salı 2, Çarşamba 4,
    // Perşembe 8, Cuma 16, Cumartesi 32, Pazar 64. Varsayılan hafta içi 08:00–17:00. Bitiş başlangıçtan önceyse gece vardiyası
    // (örnek 22:00–06:00; gün, vardiyanın başladığı gündür). Mesai dışı ekibe iş yine atanabilir, yalnızca "şu an mesai dışı" görünür
    public const int WeekdaysMask = 1 | 2 | 4 | 8 | 16;

    public int WorkDays { get; set; } = WeekdaysMask;
    public TimeOnly WorkStartsAt { get; set; } = new(8, 0);
    public TimeOnly WorkEndsAt { get; set; } = new(17, 0);

    // Pasif ekibe iş atanmaz; geçmiş iş emirleri bozulmasın diye ekip silinmez, pasif yapılır
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<TeamMember> Members { get; set; } = new();

    // Uzmanlık: ekibin baktığı ihbar kategorileri (ROAD_DAMAGE, LIGHTING...)
    public List<TeamSkill> Skills { get; set; } = new();
}
