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

    // İhbar elle başka bir ihbarla birleştirildi; süreç ana ihbar üzerinden ilerler. Ayrılırsa yeniden Proposed olur
    Withdrawn
}
