namespace ReportService.Clients;

// Bir ihbarın aday kurum ve birimleri; yalnızca sunucu içi yetki kontrolü için (vatandaşa dönmez)
public record RouteCandidate(Guid OrganizationId, Guid DepartmentId, string Status);

public record RouteCandidates(List<RouteCandidate> Candidates, Guid? AcceptedByOrganizationId, Guid? AcceptedByDepartmentId)
{
    public static readonly RouteCandidates None = new(new List<RouteCandidate>(), null, null);

    // Birim bu ihbarda söz sahibi mi: önerildi ya da üstlendi (reddettiyse, kapandıysa ya da geri çekildiyse değil)
    public bool IsActiveFor(Guid organizationId, Guid departmentId) =>
        Candidates.Any(candidate => candidate.OrganizationId == organizationId && candidate.DepartmentId == departmentId
            && candidate.Status is "Proposed" or "Accepted");

    // Birimin havuzunda görünür mü: geri çekilmedikçe (reddettiği de görünür, "reddettiniz" yazar)
    public bool IsVisibleFor(Guid organizationId, Guid departmentId) =>
        Candidates.Any(candidate => candidate.OrganizationId == organizationId && candidate.DepartmentId == departmentId
            && candidate.Status != "Withdrawn");
}
