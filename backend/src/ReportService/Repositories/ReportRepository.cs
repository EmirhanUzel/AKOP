using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

using ReportService.Data;
using ReportService.Models;

namespace ReportService.Repositories;

public class ReportRepository : IReportRepository
{
    private readonly ReportDbContext _reportDbContext;

    public ReportRepository(ReportDbContext reportDbContext)
    {
        _reportDbContext = reportDbContext;
    }

    public async Task AddAsync(Report report)
    {
        await _reportDbContext.Reports.AddAsync(report);
        await _reportDbContext.SaveChangesAsync();
    } 
    public async Task<List<Report>> GetByCitizenIdAsync (string citizenId)
    {
        return await _reportDbContext.Reports
            .AsNoTracking()
            .Include(report => report.Images)
            .Where(report => report.CitizenId == citizenId)
            .OrderByDescending(report => report.CreatedAt)
            .ToListAsync();
    }

    // İhbar yalnızca sahibi olan vatandaşa döner; değilse null
    public async Task<Report?> GetCitizenReportAsync(Guid reportId, string citizenId)
    {
        return await _reportDbContext.Reports
            .AsNoTracking()
            .Include(report => report.Images)
            .FirstOrDefaultAsync(report =>
                report.Id == reportId &&
                report.CitizenId == citizenId);
    }

    // Fotoğraf yalnızca ihbarın sahibi olan vatandaşa döner; değilse null
    public async Task<ReportImage?> GetCitizenImageAsync(Guid reportId, Guid imageId, string citizenId)
    {
        return await _reportDbContext.ReportImages
            .AsNoTracking()
            .FirstOrDefaultAsync(image =>
                image.Id == imageId &&
                image.ReportId == reportId &&
                image.Report.CitizenId == citizenId);
    }

    // Sahiplik kontrolü yapmaz; yalnızca sunucu içi işler (mükerrer bağlama) için
    public async Task<Report?> GetByIdAsync(Guid reportId)
    {
        return await _reportDbContext.Reports
            .AsNoTracking()
            .FirstOrDefaultAsync(report => report.Id == reportId);
    }

    // Ana ihbara bağlanmış ihbar sayısı (ana ihbarın kendisi hariç)
    public async Task<int> CountLinkedAsync(Guid rootReportId)
    {
        return await _reportDbContext.Reports
            .CountAsync(report => report.DuplicateOfReportId == rootReportId);
    }

    // Birden fazla ana ihbar için tek sorguda bağlı ihbar sayıları; bağlısı olmayan ana ihbar sözlükte yer almaz
    public async Task<Dictionary<Guid, int>> CountLinkedAsync(IReadOnlyCollection<Guid> rootReportIds)
    {
        return await _reportDbContext.Reports
            .Where(report => report.DuplicateOfReportId != null && rootReportIds.Contains(report.DuplicateOfReportId.Value))
            .GroupBy(report => report.DuplicateOfReportId!.Value)
            .Select(group => new { RootId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.RootId, group => group.Count);
    }

    // Her grubu (ana ihbar + bağlıları) bildiren farklı vatandaş sayısı. Aynı kişinin birden fazla ihbarı bir kişi sayılır;
    // öncelikteki "N kişi bildirdi" buna dayanır. Listede olmayan ana ihbar sözlükte yer almaz
    public async Task<Dictionary<Guid, int>> CountReportersAsync(IReadOnlyCollection<Guid> rootReportIds)
    {
        return await _reportDbContext.Reports
            .Where(report => rootReportIds.Contains(report.Id)
                || (report.DuplicateOfReportId != null && rootReportIds.Contains(report.DuplicateOfReportId.Value)))
            .GroupBy(report => report.DuplicateOfReportId ?? report.Id)
            .Select(group => new { RootId = group.Key, Count = group.Select(report => report.CitizenId).Distinct().Count() })
            .ToDictionaryAsync(group => group.RootId, group => group.Count);
    }

    // Fotoğrafsız; sahiplik kontrolü yapmaz, yalnızca sunucu içi hesaplar (durum, öncelik) için
    public async Task<Dictionary<Guid, Report>> GetByIdsAsync(IReadOnlyCollection<Guid> reportIds)
    {
        return await _reportDbContext.Reports
            .AsNoTracking()
            .Where(report => reportIds.Contains(report.Id))
            .ToDictionaryAsync(report => report.Id);
    }

    // Ana ihbarın ve ona bağlı ihbarların fotoğraf vektörleri; aynı sorunun farklı açılardan fotoğrafları da karşılaştırılır
    public async Task<List<float[]>> GetGroupEmbeddingsAsync(Guid rootReportId)
    {
        return await _reportDbContext.ReportImages
            .Where(image =>
                image.Embedding != null &&
                (image.ReportId == rootReportId || image.Report.DuplicateOfReportId == rootReportId))
            .Select(image => image.Embedding!)
            .ToListAsync();
    }

    // Havuz: il/ilçesi bulunmuş ana ihbarlar (bağlı ihbarlar ana ihbarın içinde sayılır).
    // shortcut: il karşılaştırması Türkçe karakterden bağımsız olduğu için bellekte yapılır; ihbar sayısı büyüyünce normalize il kolonu gerekir
    public async Task<Report?> GetWithImagesAsync(Guid reportId)
    {
        return await _reportDbContext.Reports
            .AsNoTracking()
            .Include(report => report.Images)
            .FirstOrDefaultAsync(report => report.Id == reportId);
    }

    public async Task<List<Report>> GetRootsWithCityAsync()
    {
        return await _reportDbContext.Reports
            .AsNoTracking()
            .Include(report => report.Images)
            .Where(report => report.DuplicateOfReportId == null && report.City != null)
            .ToListAsync();
    }

    // Yalnızca "Onay bekleyen" ihbar "Devam eden" olur; ihbar yoksa false
    public async Task<bool> MarkInProgressAsync(Guid reportId)
    {
        var report = await _reportDbContext.Reports.FirstOrDefaultAsync(report => report.Id == reportId);

        if (report == null)
        {
            return false;
        }

        if (report.Status == ReportStatus.Pending)
        {
            report.Status = ReportStatus.InProgress;
            await _reportDbContext.SaveChangesAsync();
        }

        return true;
    }

    // Değiştirilecek ihbar (izlenir); sahiplik kontrolü yapmaz, yetki serviste denetlenir
    public async Task<Report?> GetForUpdateAsync(Guid reportId)
    {
        return await _reportDbContext.Reports.FirstOrDefaultAsync(report => report.Id == reportId);
    }

    public async Task<List<Report>> GetLinkedForUpdateAsync(Guid rootReportId)
    {
        return await _reportDbContext.Reports
            .Where(report => report.DuplicateOfReportId == rootReportId)
            .ToListAsync();
    }

    // Havuzdaki bağlı ihbar listesi için; fotoğraf vektörleriyle, izlenmez
    public async Task<List<Report>> GetLinkedWithImagesAsync(IReadOnlyCollection<Guid> rootReportIds)
    {
        return await _reportDbContext.Reports
            .AsNoTracking()
            .Include(report => report.Images)
            .Where(report => report.DuplicateOfReportId != null && rootReportIds.Contains(report.DuplicateOfReportId.Value))
            .ToListAsync();
    }

    public void AddLinkEvent(ReportLinkEvent linkEvent)
    {
        _reportDbContext.ReportLinkEvents.Add(linkEvent);
    }

    public void AddCategoryChange(ReportCategoryChange change)
    {
        _reportDbContext.ReportCategoryChanges.Add(change);
    }

    public void AddInfoRequest(ReportInfoRequest infoRequest)
    {
        _reportDbContext.ReportInfoRequests.Add(infoRequest);
    }

    public void AddImage(ReportImage image)
    {
        _reportDbContext.ReportImages.Add(image);
    }

    public async Task<bool> HasOpenInfoRequestAsync(Guid reportId)
    {
        return await _reportDbContext.ReportInfoRequests
            .AnyAsync(infoRequest => infoRequest.ReportId == reportId && infoRequest.AnsweredAt == null);
    }

    public async Task<List<ReportInfoRequest>> GetInfoRequestsAsync(IReadOnlyCollection<Guid> reportIds)
    {
        if (reportIds.Count == 0)
        {
            return new List<ReportInfoRequest>();
        }

        return await _reportDbContext.ReportInfoRequests
            .AsNoTracking()
            .Where(infoRequest => reportIds.Contains(infoRequest.ReportId))
            .OrderBy(infoRequest => infoRequest.CreatedAt)
            .ToListAsync();
    }

    public async Task<ReportInfoRequest?> GetInfoRequestForUpdateAsync(Guid reportId, Guid infoRequestId)
    {
        return await _reportDbContext.ReportInfoRequests
            .FirstOrDefaultAsync(infoRequest => infoRequest.Id == infoRequestId && infoRequest.ReportId == reportId);
    }

    public async Task<List<ReportImage>> GetInfoRequestImagesAsync(IReadOnlyCollection<Guid> infoRequestIds)
    {
        if (infoRequestIds.Count == 0)
        {
            return new List<ReportImage>();
        }

        return await _reportDbContext.ReportImages
            .AsNoTracking()
            .Where(image => image.InfoRequestId != null && infoRequestIds.Contains(image.InfoRequestId.Value))
            .OrderBy(image => image.CreatedAt)
            .ToListAsync();
    }

    // Sahiplik kontrolü yapmaz; kurumun il yetkisi serviste denetlenir
    public async Task<ReportImage?> GetImageAsync(Guid reportId, Guid imageId)
    {
        return await _reportDbContext.ReportImages
            .AsNoTracking()
            .FirstOrDefaultAsync(image => image.Id == imageId && image.ReportId == reportId);
    }

    public async Task SaveChangesAsync()
    {
        await _reportDbContext.SaveChangesAsync();
    }

    // PostGIS: IsWithinDistance → ST_DWithin, Distance → ST_Distance; geography kolonunda ikisi de metre
    public async Task<List<NearbyReport>> GetNearbyOpenAsync(Point point, double radiusMeters, string? categoryCode, int limit)
    {
        var query = _reportDbContext.Reports
            .AsNoTracking()
            .Where(report =>
                report.Status != ReportStatus.Resolved &&
                report.Location.IsWithinDistance(point, radiusMeters));

        if (categoryCode != null)
        {
            query = query.Where(report => report.CategoryCode == categoryCode);
        }

        return await query
            .Select(report => new NearbyReport
            {
                Report = report,
                DistanceMeters = report.Location.Distance(point)
            })
            .OrderBy(nearby => nearby.DistanceMeters)
            .Take(limit)
            .ToListAsync();
    }


}