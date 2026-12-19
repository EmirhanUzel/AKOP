using RoutingService.Models;

namespace RoutingService.Routing;

public enum RouteState
{
    // Uygun kurum yok ya da il/ilçe bulunamadı
    Unrouted,

    // En az bir kurum değerlendiriyor
    Proposed,

    // Bir kurum üstlendi
    Accepted,

    // Tüm adaylar reddetti
    Rejected
}

public static class RouteStates
{
    // Bir ihbarın adaylarından genel durum
    public static RouteState From(IReadOnlyCollection<ReportCandidate> candidates)
    {
        // Geri çekilen adaylar sayılmaz: ihbar birleştirildiyse kendi başına yönlendirilmiş sayılmaz
        candidates = candidates.Where(candidate => candidate.Status != CandidateStatus.Withdrawn).ToList();

        if (candidates.Count == 0)
        {
            return RouteState.Unrouted;
        }

        if (candidates.Any(candidate => candidate.Status == CandidateStatus.Accepted))
        {
            return RouteState.Accepted;
        }

        if (candidates.All(candidate => candidate.Status == CandidateStatus.Rejected))
        {
            return RouteState.Rejected;
        }

        return RouteState.Proposed;
    }
}
