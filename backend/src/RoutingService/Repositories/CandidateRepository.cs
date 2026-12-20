using Microsoft.EntityFrameworkCore;

using RoutingService.Data;
using RoutingService.Models;

namespace RoutingService.Repositories;

public class CandidateRepository : ICandidateRepository
{
    private readonly RoutingDbContext _routingDbContext;

    public CandidateRepository(RoutingDbContext routingDbContext)
    {
        _routingDbContext = routingDbContext;
    }

    public async Task<List<ReportCandidate>> GetByReportIdsAsync(IReadOnlyCollection<Guid> reportIds)
    {
        return await _routingDbContext.ReportCandidates
            .AsNoTracking()
            .Where(candidate => reportIds.Contains(candidate.ReportId))
            .OrderBy(candidate => candidate.ProposedAt)
            .ToListAsync();
    }

    public async Task<List<ReportCandidate>> GetByOrganizationIdAsync(Guid organizationId)
    {
        return await _routingDbContext.ReportCandidates
            .AsNoTracking()
            .Where(candidate => candidate.OrganizationId == organizationId)
            .OrderByDescending(candidate => candidate.ProposedAt)
            .ToListAsync();
    }

    public async Task<ReportCandidate?> GetForUpdateAsync(Guid candidateId)
    {
        return await _routingDbContext.ReportCandidates
            .FirstOrDefaultAsync(candidate => candidate.Id == candidateId);
    }

    public async Task<List<ReportCandidate>> GetOthersForUpdateAsync(Guid reportId, Guid candidateId)
    {
        return await _routingDbContext.ReportCandidates
            .Where(candidate => candidate.ReportId == reportId && candidate.Id != candidateId)
            .ToListAsync();
    }

    public async Task<List<ReportCandidate>> GetByReportIdForUpdateAsync(Guid reportId)
    {
        return await _routingDbContext.ReportCandidates
            .Where(candidate => candidate.ReportId == reportId)
            .OrderBy(candidate => candidate.ProposedAt)
            .ToListAsync();
    }

    public async Task AddRangeAsync(IEnumerable<ReportCandidate> candidates)
    {
        await _routingDbContext.ReportCandidates.AddRangeAsync(candidates);
        await _routingDbContext.SaveChangesAsync();
    }

    public void AddCandidate(ReportCandidate candidate)
    {
        _routingDbContext.ReportCandidates.Add(candidate);
    }

    public void AddDecision(RoutingDecision decision)
    {
        _routingDbContext.RoutingDecisions.Add(decision);
    }

    public async Task SaveChangesAsync()
    {
        await _routingDbContext.SaveChangesAsync();
    }
}
