using Microsoft.EntityFrameworkCore;

using RoutingService.Clients;
using RoutingService.DTOs;
using RoutingService.Models;
using RoutingService.Repositories;
using RoutingService.Routing;

namespace RoutingService.Services;

public class RouteService : IRouteService
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IInstitutionClient _institutionClient;
    private readonly ILogger<RouteService> _logger;

    public RouteService(
        ICandidateRepository candidateRepository,
        IInstitutionClient institutionClient,
        ILogger<RouteService> logger)
    {
        _candidateRepository = candidateRepository;
        _institutionClient = institutionClient;
        _logger = logger;
    }

    // İdempotent: ihbarın adayları zaten varsa hiçbir şey yapmaz, mevcut özeti döner.
    // Uygun kurum bulunamazsa aday yazılmaz; ileride kurum eklenince aynı istek yeniden denenebilir.
    // shortcut: InstitutionService kapalıysa ihbar yönlendirilmez ve kendiliğinden yeniden denenmez (kuyruk/outbox sonraki iş)
    public async Task<RouteSummaryDto> RouteAsync(CreateRouteDto dto)
    {
        var existing = await _candidateRepository.GetByReportIdsAsync(new[] { dto.ReportId });

        if (existing.Count > 0)
        {
            return ToSummary(dto.ReportId, existing);
        }

        if (string.IsNullOrWhiteSpace(dto.CategoryCode) || string.IsNullOrWhiteSpace(dto.City))
        {
            _logger.LogInformation("İhbar {ReportId} yönlendirilemedi: kategori ya da il yok.", dto.ReportId);
            return ToSummary(dto.ReportId, existing);
        }

        var responsible = await _institutionClient.GetResponsibleAsync(dto.CategoryCode, dto.City, dto.District);

        if (responsible.Count == 0)
        {
            _logger.LogInformation(
                "İhbar {ReportId} için uygun kurum yok: {Category}, {City}/{District}",
                dto.ReportId, dto.CategoryCode, dto.City, dto.District);
            return ToSummary(dto.ReportId, existing);
        }

        var candidates = responsible
            .Select(organization => new ReportCandidate
            {
                ReportId = dto.ReportId,
                OrganizationId = organization.OrganizationId,
                OrganizationName = organization.OrganizationName,
                DepartmentId = organization.DepartmentId,
                DepartmentName = organization.DepartmentName
            })
            .ToList();

        try
        {
            await _candidateRepository.AddRangeAsync(candidates);
        }
        catch (DbUpdateException)
        {
            // Aynı ihbar için iki istek yarıştı; diğeri yazdı, onun sonucu döner
            return ToSummary(dto.ReportId, await _candidateRepository.GetByReportIdsAsync(new[] { dto.ReportId }));
        }

        return ToSummary(dto.ReportId, candidates);
    }

    public async Task<List<RouteSummaryDto>> GetSummariesAsync(IReadOnlyCollection<Guid> reportIds)
    {
        var candidates = await _candidateRepository.GetByReportIdsAsync(reportIds);
        var byReport = candidates.ToLookup(candidate => candidate.ReportId);

        return reportIds
            .Distinct()
            .Select(reportId => ToSummary(reportId, byReport[reportId].ToList()))
            .ToList();
    }

    public static RouteSummaryDto ToSummary(Guid reportId, IReadOnlyCollection<ReportCandidate> candidates)
    {
        return new RouteSummaryDto
        {
            ReportId = reportId,
            State = RouteStates.From(candidates).ToString(),
            Organizations = candidates
                .Select(candidate => new RouteOrganizationDto
                {
                    Name = candidate.OrganizationName,
                    DepartmentName = candidate.DepartmentName,
                    Status = candidate.Status.ToString()
                })
                .ToList(),
            AcceptedBy = candidates
                .FirstOrDefault(candidate => candidate.Status == CandidateStatus.Accepted)
                ?.OrganizationName
        };
    }
}
