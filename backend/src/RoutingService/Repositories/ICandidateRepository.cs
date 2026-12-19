using RoutingService.Models;

namespace RoutingService.Repositories;

public interface ICandidateRepository
{
    Task<List<ReportCandidate>> GetByReportIdsAsync(IReadOnlyCollection<Guid> reportIds);
    Task<List<ReportCandidate>> GetByOrganizationIdAsync(Guid organizationId);
    Task<ReportCandidate?> GetForUpdateAsync(Guid candidateId);
    Task<List<ReportCandidate>> GetOthersForUpdateAsync(Guid reportId, Guid candidateId);
    Task<List<ReportCandidate>> GetByReportIdForUpdateAsync(Guid reportId);
    Task AddRangeAsync(IEnumerable<ReportCandidate> candidates);
    void AddCandidate(ReportCandidate candidate);
    void AddDecision(RoutingDecision decision);
    Task SaveChangesAsync();
}
