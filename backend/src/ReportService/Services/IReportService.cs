using ReportService.DTOs;


namespace ReportService.Services;


public interface IReportService
{
    Task<ReportResponseDto> CreateAsync(CreateReportDto dto, string citizenId);
    Task<List<ReportResponseDto>> GetMineAsync (string citizenId);
    Task<ReportResponseDto?> GetMineByIdAsync(Guid reportId, string citizenId);
    List<CategoryDto> GetCategories();
    Task<ReportImageFile?> GetImageAsync(Guid reportId, Guid imageId, string citizenId);
    // department verilirse (birim hesabı) yalnızca birimin aday olduğu ihbarlar
    Task<List<PoolReportDto>> GetPoolAsync(string organizationCity, DepartmentScope? department = null);
    // Havuzdaki tek ana ihbar (havuzla aynı biçim); ilde değilse, bağlı ihbarsa ya da birime yönlendirilmemişse null
    Task<PoolReportDto?> GetPoolItemAsync(Guid reportId, string organizationCity, DepartmentScope? department = null);
    Task<List<ReviewQueueItemDto>> GetReviewQueueAsync(string organizationCity, DepartmentScope? department = null);
    Task<ReportImageFile?> GetPoolImageAsync(Guid reportId, Guid imageId, string organizationCity);
    Task<bool> MarkAcceptedAsync(Guid reportId);
}

// Birim hesabının görebildiği ihbarlar: kurumun bu birimine yönlendirilenler
public record DepartmentScope(Guid OrganizationId, Guid DepartmentId);
