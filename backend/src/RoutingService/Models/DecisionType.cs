namespace RoutingService.Models;

public enum DecisionType
{
    Accepted,
    Rejected,

    // İhbarın kategorisi düzeltildi ya da ihbar gruptan ayrıldı; aday yeniden açıldı, geri çekildi ya da birimi değişti
    Rerouted,

    // Kurum ihbarı kendi içinde başka bir birime aktardı
    DepartmentChanged,

    // Hiçbir birime yönlendirilemeyen ihbarı kurum bir birimine atadı (karar A)
    Assigned
}
