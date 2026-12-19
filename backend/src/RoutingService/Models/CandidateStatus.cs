namespace RoutingService.Models;

public enum CandidateStatus
{
    // Kuruma önerildi, değerlendiriliyor
    Proposed,

    // Kurum üstlendi; bir ihbarda yalnızca bir aday
    Accepted,

    // Kurum reddetti
    Rejected,

    // Başka bir kurum üstlendiği için kapandı
    Closed,

    // Kurum artık bu ihbarın adayı değil: ihbar başka bir ihbarla birleştirildi ya da kategorisi düzeltildi ve kurum yeni
    // kategoriden sorumlu değil. Yeniden yönlendirmede kurum yine sorumluysa Proposed olur
    Withdrawn
}
