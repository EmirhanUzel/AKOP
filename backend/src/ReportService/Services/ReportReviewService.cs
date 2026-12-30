using System.Text.Json;

using ReportService.Constants;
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

        // Birleştirilen ihbar birimin kendi ihbarı olmalı; hedef ildeki herhangi bir ihbar olabilir
        await DepartmentAccess.EnsureActiveAsync(_routingClient, sourceRootId, reviewer);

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

        await DepartmentAccess.EnsureActiveAsync(_routingClient, report.DuplicateOfReportId.Value, reviewer);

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

        // Otomatik bağlanan ihbar hiç yönlendirilmemişti; elle birleştirilen ihbarın geri çekilen adayları yeniden açılır,
        // ret kararları kalır. shortcut: yönlendirme başarısız olursa ihbar ayrılmış ama yönlendirilmemiş kalır
        try
        {
            await _routingClient.RerouteAsync(
                report.Id, report.CategoryCode, report.City, report.District, reopenRejected: false, reviewer.UserId);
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

    // Üstlenen kurum işi bitirince ihbarı kapatır; bağlı ihbarlar da çözülür (vatandaş "Çözüldü"yü ana ihbardan
    // devralmaz, kendi durumunu görür). Üstlenen kurum RoutingService'ten sorulur (tek doğru kaynak orası)
    public async Task<ReportStatusDto> ResolveAsync(Guid reportId, Reviewer reviewer)
    {
        var report = await GetInCityAsync(reportId, reviewer);

        if (report.DuplicateOfReportId != null)
        {
            throw new ArgumentException("Bağlı ihbar ana ihbar üzerinden çözülür.");
        }

        switch (report.Status)
        {
            case ReportStatus.Resolved:
                throw new InvalidOperationException("İhbar zaten çözüldü.");
            case ReportStatus.Pending:
                throw new InvalidOperationException("Önce ihbarı üstlenmelisiniz.");
        }

        await DepartmentAccess.EnsureAcceptedByAsync(_routingClient, report.Id, reviewer);

        return await MarkResolvedAsync(report);
    }

    // WorkOrderService: iş emri tamamlandı. Yalnızca ihbarı üstlenen birimin iş emri çözer.
    // İhbar zaten çözüldüyse (birim "Çözüldü" demiş) bir şey değişmez; iş emri yine tamamlanır
    public async Task<ReportStatusDto> ResolveByWorkOrderAsync(Guid reportId, Guid organizationId, Guid departmentId)
    {
        var report = await _reportRepository.GetForUpdateAsync(reportId)
            ?? throw new KeyNotFoundException("İhbar bulunamadı.");

        if (report.DuplicateOfReportId != null)
        {
            throw new ArgumentException("Bağlı ihbar ana ihbar üzerinden çözülür.");
        }

        switch (report.Status)
        {
            case ReportStatus.Resolved:
                return new ReportStatusDto { ReportId = report.Id, Status = report.Status.ToString() };
            case ReportStatus.Pending:
                throw new InvalidOperationException("İhbar henüz üstlenilmedi.");
        }

        await DepartmentAccess.EnsureAcceptedByAsync(
            _routingClient, report.Id, new Reviewer("", organizationId, "", "", departmentId));

        return await MarkResolvedAsync(report);
    }

    // Ana ihbar çözülünce bağlı ihbarlar da çözülür (vatandaş kendi ihbarında "Çözüldü" görsün)
    private async Task<ReportStatusDto> MarkResolvedAsync(Report report)
    {
        report.Status = ReportStatus.Resolved;

        foreach (var linked in await _reportRepository.GetLinkedForUpdateAsync(report.Id))
        {
            linked.Status = ReportStatus.Resolved;
        }

        await _reportRepository.SaveChangesAsync();

        return new ReportStatusDto { ReportId = report.Id, Status = report.Status.ToString() };
    }

    // Karar A: kurum, sahipsiz (ya da kendisine düşmemiş) ihbarı bir birimine atar. Birim, kurumun kendi listesinden
    // controller'da doğrulanır. Bir kurum üstlendiyse 409
    public async Task<RoutingDto> AssignAsync(Guid reportId, DepartmentInfo department, Reviewer reviewer)
    {
        var report = await GetInCityAsync(reportId, reviewer);

        if (report.DuplicateOfReportId != null)
        {
            throw new ArgumentException("Bağlı ihbar ana ihbar üzerinden atanır.");
        }

        if (report.Status == ReportStatus.Resolved)
        {
            throw new InvalidOperationException("Çözülmüş ihbar atanamaz.");
        }

        return await _routingClient.AssignAsync(
            report.Id, reviewer.OrganizationId, reviewer.OrganizationName, department.Id, department.Name, reviewer.UserId);
    }

    // "Yönlendirilemedi" ihbarı için: servis o an kapalıydı ya da sonradan birim eklendi. Sorumlular yeniden aranır,
    // ret kararları olduğu gibi kalır
    public async Task<RoutingDto> RerouteAsync(Guid reportId, Reviewer reviewer)
    {
        var report = await GetInCityAsync(reportId, reviewer);

        if (report.DuplicateOfReportId != null)
        {
            throw new ArgumentException("Bağlı ihbar ana ihbar üzerinden yönlendirilir.");
        }

        if (report.Status == ReportStatus.Resolved)
        {
            throw new InvalidOperationException("Çözülmüş ihbar yönlendirilemez.");
        }

        return await _routingClient.RerouteAsync(
            report.Id, report.CategoryCode, report.City, report.District, reopenRejected: false, reviewer.UserId);
    }

    // Vatandaş yanlış kategori seçtiyse kurum düzeltir. Grup aynı sorunu anlattığı için bağlı ihbarlar da değişir.
    // Önce RoutingService yeni kategoriye göre yeniden yönlendirir; bir kurum üstlendiyse (409) hiçbir şey değişmez
    public async Task<CategoryChangeResultDto> ChangeCategoryAsync(
        Guid reportId, string categoryCode, string? subcategoryCode, Reviewer reviewer)
    {
        categoryCode = categoryCode.Trim();
        subcategoryCode = string.IsNullOrWhiteSpace(subcategoryCode) ? null : subcategoryCode.Trim();

        if (!ReportCategories.All.Contains(categoryCode))
        {
            throw new ArgumentException("Geçersiz kategori kodu.");
        }

        if (subcategoryCode != null && !ReportCategories.IsSubcategoryOf(categoryCode, subcategoryCode))
        {
            throw new ArgumentException("Alt kategori seçilen kategoriye ait değil.");
        }

        var report = await GetInCityAsync(reportId, reviewer);

        if (report.DuplicateOfReportId != null)
        {
            throw new ArgumentException("Bağlı ihbarın kategorisi ana ihbarla birlikte değişir; ana ihbarı düzeltin ya da önce gruptan ayırın.");
        }

        if (report.Status == ReportStatus.Resolved)
        {
            throw new InvalidOperationException("Çözülmüş ihbarın kategorisi değiştirilemez.");
        }

        if (report.CategoryCode == categoryCode && report.SubcategoryCode == subcategoryCode)
        {
            throw new ArgumentException("İhbar zaten bu kategoride.");
        }

        await DepartmentAccess.EnsureActiveAsync(_routingClient, report.Id, reviewer);

        var routing = await _routingClient.RerouteAsync(
            report.Id, categoryCode, report.City, report.District, reopenRejected: true, reviewer.UserId);

        var group = new List<Report> { report };
        group.AddRange(await _reportRepository.GetLinkedForUpdateAsync(report.Id));

        foreach (var item in group)
        {
            _reportRepository.AddCategoryChange(new ReportCategoryChange
            {
                ReportId = item.Id,
                FromCategoryCode = item.CategoryCode,
                FromSubcategoryCode = item.SubcategoryCode,
                ToCategoryCode = categoryCode,
                ToSubcategoryCode = subcategoryCode,
                ByUserId = reviewer.UserId,
                ByOrganizationId = reviewer.OrganizationId
            });

            item.CategoryCode = categoryCode;
            item.SubcategoryCode = subcategoryCode;
            item.Answers = KeepValidAnswers(item.Answers, categoryCode);
        }

        // shortcut: kayıt başarısız olursa RoutingService yeni kategoriye göre yönlendirmiş olarak kalır
        await _reportRepository.SaveChangesAsync();

        _logger.LogInformation(
            "İhbar {ReportId} ({Count} ihbar) kategorisi {Category} yapıldı; kurum {OrganizationId}",
            report.Id, group.Count, categoryCode, reviewer.OrganizationId);

        return new CategoryChangeResultDto
        {
            ReportId = report.Id,
            CategoryCode = categoryCode,
            SubcategoryCode = subcategoryCode,
            UpdatedReportCount = group.Count,
            Routing = routing
        };
    }

    // Dinamik form cevapları kategoriye bağlı: yeni kategoride de geçerli olanlar kalır (örnek: güvenlik riski), diğerleri silinir
    public static string? KeepValidAnswers(string? answersJson, string categoryCode)
    {
        if (string.IsNullOrWhiteSpace(answersJson))
        {
            return null;
        }

        var answers = JsonSerializer.Deserialize<Dictionary<string, string>>(answersJson) ?? new();
        var questions = ReportQuestions.For(categoryCode);
        var kept = answers
            .Where(answer => questions.Any(question =>
                question.Code == answer.Key && question.Options.Any(option => option.Code == answer.Value)))
            .ToDictionary(answer => answer.Key, answer => answer.Value);

        return kept.Count == 0 ? null : JsonSerializer.Serialize(kept);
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
