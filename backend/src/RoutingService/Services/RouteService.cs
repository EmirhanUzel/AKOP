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

    // Karar A: hiçbir birime yönlendirilemeyen (ya da kurumun aday olmadığı) ihbarı kurum bir birimine atar.
    // Kurumun adayı varsa birimi değişir ve yeniden "Değerlendiriliyor" olur; yoksa yeni aday açılır.
    // Başka kurum üstlendiyse 409. Birimin kuruma ait olduğunu ReportService doğrulayıp gönderir
    public async Task<RouteSummaryDto> AssignAsync(Guid reportId, AssignRouteDto dto)
    {
        var candidates = await _candidateRepository.GetByReportIdForUpdateAsync(reportId);
        var accepted = candidates.FirstOrDefault(candidate => candidate.Status == CandidateStatus.Accepted);

        if (accepted != null)
        {
            throw new InvalidOperationException($"Bu ihbarı {accepted.OrganizationName} üstlendi.");
        }

        var candidate = candidates.FirstOrDefault(item => item.OrganizationId == dto.OrganizationId);
        string note;

        if (candidate == null)
        {
            candidate = new ReportCandidate
            {
                ReportId = reportId,
                OrganizationId = dto.OrganizationId,
                OrganizationName = dto.OrganizationName,
                DepartmentId = dto.DepartmentId,
                DepartmentName = dto.DepartmentName
            };
            _candidateRepository.AddCandidate(candidate);
            note = $"→ {dto.DepartmentName}";
        }
        else
        {
            if (candidate.Status == CandidateStatus.Proposed && candidate.DepartmentId == dto.DepartmentId)
            {
                throw new ArgumentException("İhbar zaten bu birimde.");
            }

            note = $"{candidate.DepartmentName} ({candidate.Status}) → {dto.DepartmentName}";
            candidate.DepartmentId = dto.DepartmentId;
            candidate.DepartmentName = dto.DepartmentName;
            candidate.Status = CandidateStatus.Proposed;
        }

        _candidateRepository.AddDecision(new RoutingDecision
        {
            CandidateId = candidate.Id,
            Decision = DecisionType.Assigned,
            Note = note.Length > 300 ? note[..300] : note,
            DecidedByUserId = dto.ByUserId
        });

        try
        {
            await _candidateRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new InvalidOperationException("İhbar aynı anda değişti; yeniden deneyin.");
        }

        return ToSummary(reportId, await _candidateRepository.GetByReportIdsAsync(new[] { reportId }));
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

    // İhbar elle başka bir ihbarla birleştirildi: bekleyen adaylar geri çekilir, kurumların önüne aynı sorun iki kez düşmez.
    // Bir kurum üstlendiyse birleştirilemez (409); reddeden kurumların kararı olduğu gibi kalır
    public async Task<RouteSummaryDto> WithdrawAsync(Guid reportId)
    {
        var candidates = await _candidateRepository.GetByReportIdForUpdateAsync(reportId);
        var accepted = candidates.FirstOrDefault(candidate => candidate.Status == CandidateStatus.Accepted);

        if (accepted != null)
        {
            throw new InvalidOperationException($"Bu ihbarı {accepted.OrganizationName} üstlendi; başka bir ihbarla birleştirilemez.");
        }

        foreach (var candidate in candidates.Where(candidate => candidate.Status == CandidateStatus.Proposed))
        {
            candidate.Status = CandidateStatus.Withdrawn;
        }

        await _candidateRepository.SaveChangesAsync();

        return ToSummary(reportId, candidates);
    }

    // Kategori düzeltildi ya da ihbar gruptan ayrıldı: sorumlu kurumlar güncel bilgilerle yeniden bulunur.
    // - Yine sorumlu olan kurumun adayı kalır (birimi güncellenir); geri çekilmişse yeniden açılır
    // - Artık sorumlu olmayan kurumun adayı geri çekilir
    // - Yeni sorumlu kurum aday olur
    // Bir kurum üstlendiyse hiçbir şey değişmez (409)
    public async Task<RouteSummaryDto> RerouteAsync(Guid reportId, RerouteDto dto)
    {
        var candidates = await _candidateRepository.GetByReportIdForUpdateAsync(reportId);
        var accepted = candidates.FirstOrDefault(candidate => candidate.Status == CandidateStatus.Accepted);

        if (accepted != null)
        {
            throw new InvalidOperationException($"Bu ihbarı {accepted.OrganizationName} üstlendi; yeniden yönlendirilemez.");
        }

        var responsible = string.IsNullOrWhiteSpace(dto.CategoryCode) || string.IsNullOrWhiteSpace(dto.City)
            ? new List<ResponsibleOrganization>()
            : await _institutionClient.GetResponsibleAsync(dto.CategoryCode, dto.City, dto.District);
        var byOrganization = responsible
            .GroupBy(organization => organization.OrganizationId)
            .ToDictionary(group => group.Key, group => group.First());

        foreach (var candidate in candidates)
        {
            var oldDepartment = candidate.DepartmentName;
            var oldStatus = candidate.Status;

            if (byOrganization.TryGetValue(candidate.OrganizationId, out var organization))
            {
                candidate.DepartmentId = organization.DepartmentId;
                candidate.DepartmentName = organization.DepartmentName;

                if (candidate.Status is CandidateStatus.Withdrawn or CandidateStatus.Closed
                    || (candidate.Status == CandidateStatus.Rejected && dto.ReopenRejected))
                {
                    candidate.Status = CandidateStatus.Proposed;
                }
            }
            else
            {
                candidate.Status = CandidateStatus.Withdrawn;
            }

            if (candidate.Status != oldStatus || candidate.DepartmentName != oldDepartment)
            {
                _candidateRepository.AddDecision(new RoutingDecision
                {
                    CandidateId = candidate.Id,
                    Decision = DecisionType.Rerouted,
                    Note = Describe(oldStatus, oldDepartment, candidate),
                    DecidedByUserId = dto.ByUserId
                });
            }
        }

        var existingOrganizations = candidates.Select(candidate => candidate.OrganizationId).ToHashSet();

        foreach (var organization in responsible.Where(organization => !existingOrganizations.Contains(organization.OrganizationId)))
        {
            var candidate = new ReportCandidate
            {
                ReportId = reportId,
                OrganizationId = organization.OrganizationId,
                OrganizationName = organization.OrganizationName,
                DepartmentId = organization.DepartmentId,
                DepartmentName = organization.DepartmentName
            };

            candidates.Add(candidate);
            _candidateRepository.AddCandidate(candidate);
        }

        // shortcut: bu sırada bir kurum üstlenirse yeniden yönlendirme onu ezebilir; iki işlem de kurum yöneticisinin elinde ve nadir
        await _candidateRepository.SaveChangesAsync();

        _logger.LogInformation(
            "İhbar {ReportId} yeniden yönlendirildi: {Category}, {City}/{District}, {Count} sorumlu kurum",
            reportId, dto.CategoryCode, dto.City, dto.District, responsible.Count);

        return ToSummary(reportId, candidates);
    }

    private static string Describe(CandidateStatus oldStatus, string oldDepartment, ReportCandidate candidate)
    {
        var changes = new List<string>();

        if (oldStatus != candidate.Status)
        {
            changes.Add($"{oldStatus} → {candidate.Status}");
        }

        if (oldDepartment != candidate.DepartmentName)
        {
            changes.Add($"{oldDepartment} → {candidate.DepartmentName}");
        }

        var note = string.Join("; ", changes);

        return note.Length > 300 ? note[..300] : note;
    }

    public static RouteSummaryDto ToSummary(Guid reportId, IReadOnlyCollection<ReportCandidate> candidates)
    {
        return new RouteSummaryDto
        {
            ReportId = reportId,
            State = RouteStates.From(candidates).ToString(),
            Organizations = candidates
                .Where(candidate => candidate.Status != CandidateStatus.Withdrawn)
                .Select(candidate => new RouteOrganizationDto
                {
                    OrganizationId = candidate.OrganizationId,
                    DepartmentId = candidate.DepartmentId,
                    Name = candidate.OrganizationName,
                    DepartmentName = candidate.DepartmentName,
                    Status = candidate.Status.ToString()
                })
                .ToList(),
            AcceptedBy = candidates
                .FirstOrDefault(candidate => candidate.Status == CandidateStatus.Accepted)
                ?.OrganizationName,
            AcceptedByOrganizationId = candidates
                .FirstOrDefault(candidate => candidate.Status == CandidateStatus.Accepted)
                ?.OrganizationId,
            AcceptedByDepartmentId = candidates
                .FirstOrDefault(candidate => candidate.Status == CandidateStatus.Accepted)
                ?.DepartmentId
        };
    }
}
