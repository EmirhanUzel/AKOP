using ReportService.Clients;
using ReportService.DTOs;
using ReportService.Geocoding;
using ReportService.Models;
using ReportService.Repositories;

namespace ReportService.Services;

public class ReportReviewService : IReportReviewService
{
    private readonly IReportRepository _reportRepository;
    private readonly IRoutingClient _routingClient;
    private readonly ILogger<ReportReviewService> _logger;

    public ReportReviewService(
        IReportRepository reportRepository,
        IRoutingClient routingClient,
        ILogger<ReportReviewService> logger)
    {
        _reportRepository = reportRepository;
        _routingClient = routingClient;
        _logger = logger;
    }

    // İhbar (grubuyla birlikte) hedefin grubuna bağlanır. Zincir oluşmaz: herkes hedefin ana ihbarına bağlanır.
    // Önce RoutingService'te bekleyen adaylar geri çekilir; bir kurum üstlendiyse birleştirme yapılmaz
    public async Task<ReportGroupDto> MergeAsync(Guid reportId, Guid targetReportId, Reviewer reviewer)
    {
        var report = await GetInCityAsync(reportId, reviewer);
        var target = await GetInCityAsync(targetReportId, reviewer);
        var targetRoot = target.DuplicateOfReportId == null
            ? target
            : await GetInCityAsync(target.DuplicateOfReportId.Value, reviewer);
        var sourceRootId = report.DuplicateOfReportId ?? report.Id;

        if (sourceRootId == targetRoot.Id)
        {
            throw new InvalidOperationException("İhbarlar zaten aynı grupta.");
        }

        if (report.Status == ReportStatus.Resolved || targetRoot.Status == ReportStatus.Resolved)
        {
            throw new InvalidOperationException("Çözülmüş ihbar birleştirilemez.");
        }

        if (report.CategoryCode != null && targetRoot.CategoryCode != null && report.CategoryCode != targetRoot.CategoryCode)
        {
            throw new ArgumentException("Kategorileri farklı ihbarlar birleştirilemez; önce kategoriyi düzeltin.");
        }

        // Kurum üstlendiyse RoutingService 409 döner, istemci hatası olarak yukarı çıkar
        await _routingClient.WithdrawAsync(report.Id);

        var moving = new List<Report> { report };

        if (report.DuplicateOfReportId == null)
        {
            // Ana ihbar birleştiriliyor: ona bağlı olanlar da yeni ana ihbara geçer
            moving.AddRange(await _reportRepository.GetLinkedForUpdateAsync(report.Id));
        }

        foreach (var item in moving)
        {
            _reportRepository.AddLinkEvent(new ReportLinkEvent
            {
                ReportId = item.Id,
                Action = ReportLinkAction.Merged,
                FromRootId = item.DuplicateOfReportId,
                ToRootId = targetRoot.Id,
                ByUserId = reviewer.UserId,
                ByOrganizationId = reviewer.OrganizationId
            });

            item.DuplicateOfReportId = targetRoot.Id;
        }

        await _reportRepository.SaveChangesAsync();

        _logger.LogInformation(
            "İhbar {ReportId} ({Count} ihbar) elle {RootId} ihbarına bağlandı; kurum {OrganizationId}",
            report.Id, moving.Count, targetRoot.Id, reviewer.OrganizationId);

        return new ReportGroupDto
        {
            RootReportId = targetRoot.Id,
            ReportCount = await _reportRepository.CountLinkedAsync(targetRoot.Id) + 1
        };
    }

    // "Benzer değil": bağlı ihbar gruptan ayrılır ve kendi başına kurumlara yönlendirilir
    public async Task<ReportGroupDto> UnlinkAsync(Guid reportId, Reviewer reviewer)
    {
        var report = await GetInCityAsync(reportId, reviewer);

        if (report.DuplicateOfReportId == null)
        {
            throw new ArgumentException("Bu ihbar bir gruba bağlı değil; ana ihbar ayrılamaz.");
        }

        _reportRepository.AddLinkEvent(new ReportLinkEvent
        {
            ReportId = report.Id,
            Action = ReportLinkAction.Unlinked,
            FromRootId = report.DuplicateOfReportId,
            ByUserId = reviewer.UserId,
            ByOrganizationId = reviewer.OrganizationId
        });

        report.DuplicateOfReportId = null;
        await _reportRepository.SaveChangesAsync();

        // Otomatik bağlanan ihbar hiç yönlendirilmemişti; elle birleştirilen ihbarın geri çekilen adayları yeniden açılır.
        // shortcut: yönlendirme başarısız olursa ihbar ayrılmış ama yönlendirilmemiş kalır (ihbar oluşturmadaki gibi)
        try
        {
            await _routingClient.RouteAsync(report.Id, report.CategoryCode, report.City, report.District);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(exception, "İhbar {ReportId} gruptan ayrıldı ama yönlendirilemedi.", report.Id);
        }

        return new ReportGroupDto
        {
            RootReportId = report.Id,
            ReportCount = await _reportRepository.CountLinkedAsync(report.Id) + 1
        };
    }

    // Kurum yalnızca kendi ilindeki ihbarları görür; başka ildeki ihbar da "bulunamadı" sayılır, varlığı sızmaz
    private async Task<Report> GetInCityAsync(Guid reportId, Reviewer reviewer)
    {
        var report = await _reportRepository.GetForUpdateAsync(reportId);

        if (report == null || PlaceName.Normalize(report.City) != PlaceName.Normalize(reviewer.City))
        {
            throw new KeyNotFoundException("İhbar bulunamadı.");
        }

        return report;
    }
}
