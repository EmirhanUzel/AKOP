using ReportService.Clients;
using ReportService.DTOs;

namespace ReportService.Services;

// İşlemi yapan kurum kullanıcısı; City, kurumun yetkili olduğu il. DepartmentId yalnızca birim hesabında dolu (token'dan)
public record Reviewer(string UserId, Guid OrganizationId, string City, string OrganizationName = "", Guid? DepartmentId = null)
{
    public bool IsDepartment => DepartmentId != null;
}

public interface IReportReviewService
{
    Task<ReportGroupDto> MergeAsync(Guid reportId, Guid targetReportId, Reviewer reviewer);
    Task<ReportGroupDto> UnlinkAsync(Guid reportId, Reviewer reviewer);
    Task<RoutingDto> RerouteAsync(Guid reportId, Reviewer reviewer);
    Task<ReportStatusDto> ResolveAsync(Guid reportId, Reviewer reviewer);
    Task<ReportStatusDto> ResolveByWorkOrderAsync(Guid reportId, Guid organizationId, Guid departmentId);
    Task<RoutingDto> AssignAsync(Guid reportId, DepartmentInfo department, Reviewer reviewer);
    Task<CategoryChangeResultDto> ChangeCategoryAsync(Guid reportId, string categoryCode, string? subcategoryCode, Reviewer reviewer);
}
