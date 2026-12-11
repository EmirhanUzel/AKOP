namespace ReportService.DTOs;

// RoutingService'ten gelen yönlendirme özeti; ret gerekçesi içermez
public class RoutingDto
{
    // Unrouted, Proposed, Accepted, Rejected
    public string State { get; set; } = "";

    public List<RoutingOrganizationDto> Organizations { get; set; } = new();

    // Üstlenen kurumun adı; yoksa null
    public string? AcceptedBy { get; set; }
}

public class RoutingOrganizationDto
{
    public string Name { get; set; } = "";
    public string DepartmentName { get; set; } = "";

    // Proposed, Accepted, Rejected, Closed
    public string Status { get; set; } = "";
}
