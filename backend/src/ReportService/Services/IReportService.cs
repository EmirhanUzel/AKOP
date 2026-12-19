using ReportService.DTOs;


namespace ReportService.Services;


public interface IReportService
{
    Task<ReportResponseDto> CreateAsync(CreateReportDto dto, string citizenId);
    Task<List<ReportResponseDto>> GetMineAsync (string citizenId);
    Task<ReportResponseDto?> GetMineByIdAsync(Guid reportId, string citizenId);
    List<CategoryDto> GetCategories();
    Task<ReportImageFile?> GetImageAsync(Guid reportId, Guid imageId, string citizenId);
    Task<List<PoolReportDto>> GetPoolAsync(string organizationCity);
    Task<List<ReviewQueueItemDto>> GetReviewQueueAsync(string organizationCity);
    Task<ReportImageFile?> GetPoolImageAsync(Guid reportId, Guid imageId, string organizationCity);
    Task<bool> MarkAcceptedAsync(Guid reportId);
}