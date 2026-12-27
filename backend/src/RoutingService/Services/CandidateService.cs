using Microsoft.EntityFrameworkCore;

using RoutingService.Clients;
using RoutingService.DTOs;
using RoutingService.Models;
using RoutingService.Repositories;

namespace RoutingService.Services;

public class CandidateService : ICandidateService
{
    public const int MinRejectReasonLength = 10;

    private readonly ICandidateRepository _candidateRepository;
    private readonly IReportClient _reportClient;
    private readonly IInstitutionClient _institutionClient;
    private readonly ILogger<CandidateService> _logger;

    public CandidateService(
        ICandidateRepository candidateRepository,
        IReportClient reportClient,
        IInstitutionClient institutionClient,
        ILogger<CandidateService> logger)
    {
        _candidateRepository = candidateRepository;
        _reportClient = reportClient;
        _institutionClient = institutionClient;
        _logger = logger;
    }

    public async Task<List<CandidateResponseDto>> GetMineAsync(Guid organizationId, Guid? departmentId = null)
    {
        var candidates = (await _candidateRepository.GetByOrganizationIdAsync(organizationId))
            .Where(candidate => departmentId == null || candidate.DepartmentId == departmentId)
            .ToList();

        // Başka kurum üstlendiyse adı: "X üstlendi"
        var reportIds = candidates.Select(candidate => candidate.ReportId).Distinct().ToList();
        var acceptedBy = (await _candidateRepository.GetByReportIdsAsync(reportIds))
            .Where(candidate => candidate.Status == CandidateStatus.Accepted)
            .ToDictionary(candidate => candidate.ReportId, candidate => candidate.OrganizationName);

        return candidates
            .Select(candidate => MapToResponse(candidate, acceptedBy.GetValueOrDefault(candidate.ReportId)))
            .ToList();
    }

    // Üstlenince diğer adaylar kapanır. Başkası üstlendiyse 409; aynı anda iki istek gelirse kısmi unique index ikincisini düşürür
    public async Task<CandidateResponseDto> AcceptAsync(Guid candidateId, Guid organizationId, Guid departmentId, string userId)
    {
        var candidate = await GetOwnAsync(candidateId, organizationId, departmentId);

        EnsureProposed(candidate);

        var others = await _candidateRepository.GetOthersForUpdateAsync(candidate.ReportId, candidate.Id);
        var otherAccepted = others.FirstOrDefault(other => other.Status == CandidateStatus.Accepted);

        if (otherAccepted != null)
        {
            throw new InvalidOperationException($"Bu ihbarı {otherAccepted.OrganizationName} üstlendi.");
        }

        candidate.Status = CandidateStatus.Accepted;

        foreach (var other in others.Where(other => other.Status == CandidateStatus.Proposed))
        {
            other.Status = CandidateStatus.Closed;
        }

        _candidateRepository.AddDecision(new RoutingDecision
        {
            CandidateId = candidate.Id,
            Decision = DecisionType.Accepted,
            DecidedByUserId = userId
        });

        try
        {
            await _candidateRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new InvalidOperationException("Bu ihbarı başka bir kurum üstlendi.");
        }

        // shortcut: bildirim başarısız olursa üstlenme geri alınmaz; ihbar "Onay bekleyen"de kalır ve kayda geçer
        try
        {
            await _reportClient.NotifyAcceptedAsync(candidate.ReportId);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(exception, "İhbar {ReportId} üstlenildi ama ReportService'e bildirilemedi.", candidate.ReportId);
        }

        return MapToResponse(candidate, candidate.OrganizationName);
    }

    public async Task<CandidateResponseDto> RejectAsync(Guid candidateId, Guid organizationId, Guid departmentId, string userId, string reason)
    {
        var trimmedReason = reason.Trim();

        if (trimmedReason.Length < MinRejectReasonLength)
        {
            throw new ArgumentException($"Ret gerekçesi en az {MinRejectReasonLength} karakter olmalıdır.");
        }

        var candidate = await GetOwnAsync(candidateId, organizationId, departmentId);

        EnsureProposed(candidate);

        candidate.Status = CandidateStatus.Rejected;

        _candidateRepository.AddDecision(new RoutingDecision
        {
            CandidateId = candidate.Id,
            Decision = DecisionType.Rejected,
            RejectReason = trimmedReason,
            DecidedByUserId = userId
        });

        await _candidateRepository.SaveChangesAsync();

        return MapToResponse(candidate, null);
    }

    // Başka kurumun adayı da "bulunamadı" sayılır; varlığı sızmasın
    // Kurum ihbarı kendi içinde başka bir birime aktarır. Üstlendikten sonra da yapılabilir; ihbarın durumu değişmez.
    // Birimin reddi "bu birimin işi değil" sayılır: kurum ihbarı başka birime verince aday yeniden "Değerlendiriliyor" olur.
    // Ret kaydı RoutingDecision'da kalır
    public async Task<CandidateResponseDto> ChangeDepartmentAsync(
        Guid candidateId,
        Guid organizationId,
        string userId,
        Guid departmentId,
        string authorizationHeader)
    {
        var candidate = await GetOwnAsync(candidateId, organizationId);
        var reopening = candidate.Status == CandidateStatus.Rejected;

        if (candidate.Status is not (CandidateStatus.Proposed or CandidateStatus.Accepted) && !reopening)
        {
            EnsureProposed(candidate);
        }

        if (reopening)
        {
            var others = await _candidateRepository.GetOthersForUpdateAsync(candidate.ReportId, candidate.Id);
            var otherAccepted = others.FirstOrDefault(other => other.Status == CandidateStatus.Accepted);

            if (otherAccepted != null)
            {
                throw new InvalidOperationException($"Bu ihbarı {otherAccepted.OrganizationName} üstlendi.");
            }
        }

        if (candidate.DepartmentId == departmentId)
        {
            throw new ArgumentException("İhbar zaten bu birimde.");
        }

        // Birim istemciden alınan adla değil, kurumun kendi birim listesinden doğrulanır
        var departments = await _institutionClient.GetOwnDepartmentsAsync(authorizationHeader);
        var department = departments.FirstOrDefault(item => item.Id == departmentId)
            ?? throw new ArgumentException("Birim kurumunuzda bulunamadı.");

        _candidateRepository.AddDecision(new RoutingDecision
        {
            CandidateId = candidate.Id,
            Decision = DecisionType.DepartmentChanged,
            Note = reopening
                ? $"{candidate.DepartmentName} reddetti → {department.Name}"
                : $"{candidate.DepartmentName} → {department.Name}",
            DecidedByUserId = userId
        });

        candidate.DepartmentId = department.Id;
        candidate.DepartmentName = department.Name;

        if (reopening)
        {
            candidate.Status = CandidateStatus.Proposed;
        }

        await _candidateRepository.SaveChangesAsync();

        return MapToResponse(candidate, candidate.Status == CandidateStatus.Accepted ? candidate.OrganizationName : null);
    }

    // Birim hesabı yalnızca kendi birimindeki adayı görür; başka birimin adayı da "bulunamadı" sayılır
    private async Task<ReportCandidate> GetOwnAsync(Guid candidateId, Guid organizationId, Guid? departmentId = null)
    {
        var candidate = await _candidateRepository.GetForUpdateAsync(candidateId);

        if (candidate == null || candidate.OrganizationId != organizationId
            || (departmentId != null && candidate.DepartmentId != departmentId))
        {
            throw new KeyNotFoundException("Aday bulunamadı.");
        }

        return candidate;
    }

    private static void EnsureProposed(ReportCandidate candidate)
    {
        switch (candidate.Status)
        {
            case CandidateStatus.Accepted:
                throw new InvalidOperationException("Bu ihbarı zaten üstlendiniz.");
            case CandidateStatus.Rejected:
                throw new InvalidOperationException("Bu ihbarı zaten reddettiniz.");
            case CandidateStatus.Closed:
                throw new InvalidOperationException("Bu ihbarı başka bir kurum üstlendi.");
            case CandidateStatus.Withdrawn:
                throw new InvalidOperationException(
                    "Bu ihbar artık kurumunuza yönlendirilmiyor (başka bir ihbarla birleştirildi ya da kategorisi düzeltildi).");
        }
    }

    private static CandidateResponseDto MapToResponse(ReportCandidate candidate, string? acceptedByOrganizationName)
    {
        return new CandidateResponseDto
        {
            Id = candidate.Id,
            ReportId = candidate.ReportId,
            DepartmentId = candidate.DepartmentId,
            DepartmentName = candidate.DepartmentName,
            Status = candidate.Status.ToString(),
            ProposedAt = candidate.ProposedAt,
            AcceptedByOrganizationName = acceptedByOrganizationName
        };
    }
}
