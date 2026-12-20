using ReportService.DTOs;

namespace ReportService.Services;

public interface IInfoRequestService
{
    Task<InfoRequestDto> RequestAsync(Guid reportId, string question, Reviewer reviewer);
    Task<List<InfoRequestDto>> GetForOrganizationAsync(Guid reportId, Reviewer reviewer);
    Task<InfoRequestDto> AnswerAsync(Guid reportId, Guid infoRequestId, string citizenId, AnswerInfoRequestDto dto);
}
