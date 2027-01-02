namespace WorkOrderService.Models;

// Bir ihbar için sahaya çıkacak iş. İhbarı üstlenen kurumun birimi açar
public class WorkOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // ReportService'teki ana ihbar; servisler ayrı veritabanında olduğu için yabancı anahtar yok
    public Guid ReportId { get; set; }

    // İşi yapan kurum ve birim (InstitutionService)
    public Guid OrganizationId { get; set; }
    public Guid DepartmentId { get; set; }

    public string Title { get; set; } = "";
    public string? Description { get; set; }

    public WorkOrderStatus Status { get; set; } = WorkOrderStatus.Created;

    // İşi yapacak personel (IdentityService kullanıcı kimliği) ve panelde gösterilecek adı; atanmadıysa null
    public string? AssignedToUserId { get; set; }
    public string? AssignedToName { get; set; }

    // Atanan kişinin o anki ekibi; kişi seçilince kendiliğinden dolar. Ekip raporu ve ekip doluluğu bununla okunur
    public Guid? AssignedTeamId { get; set; }

    // Planlanan bitiş; geçerse panelde "gecikti" gösterilir
    public DateTime? DueAt { get; set; }

    public string CreatedByUserId { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Son durum değişikliği ya da düzenleme
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Completed ya da Cancelled olduğu an; açıkken null
    public DateTime? ClosedAt { get; set; }

    // İşlem geçmişi, eskiden yeniye
    public List<WorkOrderEvent> Events { get; set; } = new();
}
