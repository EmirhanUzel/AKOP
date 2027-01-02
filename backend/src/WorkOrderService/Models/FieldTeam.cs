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

    // Pasif ekibe iş atanmaz; geçmiş iş emirleri bozulmasın diye ekip silinmez, pasif yapılır
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<TeamMember> Members { get; set; } = new();

    // Uzmanlık: ekibin baktığı ihbar kategorileri (ROAD_DAMAGE, LIGHTING...)
    public List<TeamSkill> Skills { get; set; } = new();
}
