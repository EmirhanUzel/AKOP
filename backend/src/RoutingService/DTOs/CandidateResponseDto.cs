namespace RoutingService.DTOs;

public class CandidateResponseDto
{
    public Guid Id { get; set; }
    public Guid ReportId { get; set; }
    // Birim adı değişebilir; web birimi kimlikle eşleştirir
    public Guid DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";

    // Proposed, Accepted, Rejected, Closed, Withdrawn (ihbar başka bir ihbarla birleştirildi)
    public string Status { get; set; } = "";
    public DateTime ProposedAt { get; set; }

    // İhbarı herhangi bir kurum üstlendiyse o kurumun adı (kendisi de olabilir); yoksa null
    public string? AcceptedByOrganizationName { get; set; }
}
