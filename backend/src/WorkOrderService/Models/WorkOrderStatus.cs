namespace WorkOrderService.Models;

// İş emrinin yaşam döngüsü. Hangi durumdan hangisine geçilebileceği WorkOrderTransitions'ta
public enum WorkOrderStatus
{
    // Birim ihbarı üstlenince iş emri açılır; henüz ekibe verilmedi
    Created,

    // Bir saha personeline ya da ekibe verildi
    Assigned,

    // Ekip sahada çalışıyor
    InProgress,

    // Malzeme, hava, başka kurumun işi gibi bir nedenle bekliyor
    OnHold,

    // İş bitti; ihbar "Çözüldü" yapılabilir
    Completed,

    // Vazgeçildi (yanlış iş emri, ihbar başka kuruma geçti...)
    Cancelled
}
