using ReportService.DTOs;

namespace ReportService.Services;

// İşlemi yapan kurum yöneticisi; City, kurumun yetkili olduğu il
public record Reviewer(string UserId, Guid OrganizationId, string City, string OrganizationName = "");

public interface IReportReviewService
{
    Task<ReportGroupDto> MergeAsync(Guid reportId, Guid targetReportId, Reviewer reviewer);
    Task<ReportGroupDto> UnlinkAsync(Guid reportId, Reviewer reviewer);
    Task<RoutingDto> RerouteAsync(Guid reportId, Reviewer reviewer);
    Task<ReportStatusDto> ResolveAsync(Guid reportId, Reviewer reviewer);
    Task<CategoryChangeResultDto> ChangeCategoryAsync(Guid reportId, string categoryCode, string? subcategoryCode, Reviewer reviewer);
}
