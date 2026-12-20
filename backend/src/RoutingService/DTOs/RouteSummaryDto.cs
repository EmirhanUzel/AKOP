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
}

public class RouteOrganizationDto
{
    public string Name { get; set; } = "";
    public string DepartmentName { get; set; } = "";

    // Proposed, Accepted, Rejected, Closed (geri çekilen adaylar listede yer almaz)
    public string Status { get; set; } = "";
}
