namespace WorkOrderService.Models;

public enum WorkOrderEventType
{
    // İş emri açıldı
    Created,

    // Durum değişti (FromStatus → ToStatus)
    StatusChanged,

    // Personel atandı ya da değişti
    Assigned,

    // Yalnızca not düşüldü; durum değişmedi
    Comment
}
