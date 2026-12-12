namespace RoutingService.Models;

// İhbarın önerildiği kurum ve birim. Kurum ve birim adları öneri anındaki haliyle saklanır;
// havuz ve vatandaş yanıtı her seferinde InstitutionService'e gitmesin
public class ReportCandidate
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // ReportService'teki ihbar; servisler ayrı veritabanında olduğu için yabancı anahtar yok
    public Guid ReportId { get; set; }

    public Guid OrganizationId { get; set; }
    public string OrganizationName { get; set; } = "";
    public Guid DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";

    public CandidateStatus Status { get; set; } = CandidateStatus.Proposed;
    public DateTime ProposedAt { get; set; } = DateTime.UtcNow;

    public List<RoutingDecision> Decisions { get; set; } = new();
}
