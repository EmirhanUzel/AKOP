namespace RoutingService.DTOs;

// Vatandaşa dönen yönlendirme özeti; ret gerekçesi içermez
public class RouteSummaryDto
{
    public Guid ReportId { get; set; }

    // Unrouted, Proposed, Accepted, Rejected
    public string State { get; set; } = "";

    public List<RouteOrganizationDto> Organizations { get; set; } = new();

    // Üstlenen kurumun adı; yoksa null
    public string? AcceptedBy { get; set; }

    // Üstlenen kurumun kimliği; ReportService "yalnızca üstlenen kurum" kontrolünde kullanır, vatandaşa iletilmez
    public Guid? AcceptedByOrganizationId { get; set; }

    // Üstlenen birimin kimliği; ReportService "yalnızca üstlenen birim çözer" kontrolünde kullanır
    public Guid? AcceptedByDepartmentId { get; set; }
}

public class RouteOrganizationDto
{
    // ReportService birim yetkisi için okur (birim bu ihbarın adayı mı); vatandaşa iletilmez
    public Guid OrganizationId { get; set; }
    public Guid DepartmentId { get; set; }

    public string Name { get; set; } = "";
    public string DepartmentName { get; set; } = "";

    // Proposed, Accepted, Rejected, Closed (geri çekilen adaylar listede yer almaz)
    public string Status { get; set; } = "";
}
