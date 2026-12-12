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
    Closed
}
