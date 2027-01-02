using NetTopologySuite.Geometries;

using ReportService.Models;

namespace ReportService.Repositories;

public interface IReportRepository
{
    Task AddAsync(Report report);
    Task<List<Report>> GetByCitizenIdAsync (string citizenId);
    Task<Report?> GetCitizenReportAsync(Guid reportId, string citizenId);
    Task<ReportImage?> GetCitizenImageAsync(Guid reportId, Guid imageId, string citizenId);
    Task<List<NearbyReport>> GetNearbyOpenAsync(Point point, double radiusMeters, string? categoryCode, int limit);
    Task<Report?> GetByIdAsync(Guid reportId);
    Task<int> CountLinkedAsync(Guid rootReportId);
    Task<Dictionary<Guid, int>> CountLinkedAsync(IReadOnlyCollection<Guid> rootReportIds);
    Task<Dictionary<Guid, int>> CountReportersAsync(IReadOnlyCollection<Guid> rootReportIds);
    Task<Dictionary<Guid, Report>> GetByIdsAsync(IReadOnlyCollection<Guid> reportIds);
    Task<List<float[]>> GetGroupEmbeddingsAsync(Guid rootReportId);
    Task<List<Report>> GetRootsWithCityAsync();
    Task<Report?> GetWithImagesAsync(Guid reportId);
    Task<bool> MarkInProgressAsync(Guid reportId);
    Task<Report?> GetForUpdateAsync(Guid reportId);
    Task<List<Report>> GetLinkedForUpdateAsync(Guid rootReportId);
    Task<List<Report>> GetLinkedWithImagesAsync(IReadOnlyCollection<Guid> rootReportIds);
    void AddLinkEvent(ReportLinkEvent linkEvent);
    void AddCategoryChange(ReportCategoryChange change);
    void AddInfoRequest(ReportInfoRequest infoRequest);
    void AddImage(ReportImage image);
    Task<bool> HasOpenInfoRequestAsync(Guid reportId);
    Task<List<ReportInfoRequest>> GetInfoRequestsAsync(IReadOnlyCollection<Guid> reportIds);
    Task<ReportInfoRequest?> GetInfoRequestForUpdateAsync(Guid reportId, Guid infoRequestId);
    Task<List<ReportImage>> GetInfoRequestImagesAsync(IReadOnlyCollection<Guid> infoRequestIds);
    Task<ReportImage?> GetImageAsync(Guid reportId, Guid imageId);
    Task SaveChangesAsync();
}