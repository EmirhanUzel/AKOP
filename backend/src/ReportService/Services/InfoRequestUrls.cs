using ReportService.DTOs;
using ReportService.Models;

namespace ReportService.Services;

// Aynı fotoğraf vatandaşa kendi ucundan, kuruma havuz ucundan sunulur
public static class InfoRequestUrls
{
    public static string Citizen(Guid reportId, Guid imageId) => $"/api/Reports/{reportId}/images/{imageId}";

    public static string Organization(Guid reportId, Guid imageId) => $"/api/Reports/pool/{reportId}/images/{imageId}";

    public static InfoRequestDto ToDto(
        ReportInfoRequest infoRequest,
        IEnumerable<ReportImage> images,
        Func<Guid, Guid, string> imageUrl)
    {
        return new InfoRequestDto
        {
            Id = infoRequest.Id,
            ReportId = infoRequest.ReportId,
            Question = infoRequest.Question,
            OrganizationName = infoRequest.OrganizationName,
            CreatedAt = infoRequest.CreatedAt,
            Status = infoRequest.AnsweredAt == null ? "Open" : "Answered",
            Answer = infoRequest.Answer,
            AnsweredAt = infoRequest.AnsweredAt,
            AnswerImageUrls = images
                .Where(image => image.InfoRequestId == infoRequest.Id)
                .OrderBy(image => image.CreatedAt)
                .Select(image => imageUrl(infoRequest.ReportId, image.Id))
                .ToList()
        };
    }
}
