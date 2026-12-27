namespace WorkOrderService.Models;

// İş emrinin işlem geçmişi: kim, ne zaman, ne yaptı. Kayıtlar değiştirilmez ve silinmez
public class WorkOrderEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid WorkOrderId { get; set; }
    public WorkOrder WorkOrder { get; set; } = null!;

    public WorkOrderEventType Type { get; set; }

    // Yalnızca durum değişikliklerinde dolu
    public WorkOrderStatus? FromStatus { get; set; }
    public WorkOrderStatus? ToStatus { get; set; }

    // Açıklama: bekletme ve iptal nedeni, atanan kişi, personelin notu
    public string? Note { get; set; }

    public string ByUserId { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
