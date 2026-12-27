using ReportService.DTOs;
using ReportService.Models;
using ReportService.Priority;

namespace ReportService.Services;

// Havuz ve inceleme kuyruğu aynı ihbar kartını kullanır. Vatandaş kimliği dönmez
public static class PoolItems
{
    // reporterCount: grubu bildiren farklı vatandaş sayısı (en az 1); öncelik buna göre artar
    public static T ToDto<T>(Report report, int duplicateCount, int reporterCount, bool awaitingInfo, DateTime now)
        where T : PoolReportDto, new()
    {
        var priority = PriorityCalculator.Calculate(report, Math.Max(reporterCount, 1), now);

        return new T
        {
            Id = report.Id,
            Title = report.Title,
            Description = report.Description,
            CategoryCode = report.CategoryCode,
            SubcategoryCode = report.SubcategoryCode,
            City = report.City,
            District = report.District,
            Latitude = report.Latitude,
            Longitude = report.Longitude,
            LocationDescription = report.LocationDescription,
            Answers = ReportService.ParseAnswers(report.Answers),
            Status = report.Status.ToString(),
            CreatedAt = report.CreatedAt,
            Priority = ReportService.ToPriorityDto(priority),
            DuplicateCount = duplicateCount,
            ReporterCount = Math.Max(reporterCount, 1),
            AwaitingInfo = awaitingInfo,
            ImageUrls = report.Images
                .OrderBy(image => image.CreatedAt)
                .Select(image => InfoRequestUrls.Organization(report.Id, image.Id))
                .ToList()
        };
    }

    public static PoolReportDto ToDto(Report report, int duplicateCount, int reporterCount, bool awaitingInfo, DateTime now)
    {
        return ToDto<PoolReportDto>(report, duplicateCount, reporterCount, awaitingInfo, now);
    }

    // Mesafe ve benzerlik okurken hesaplanır: elle birleştirilen ihbarlar için de dolu olur, kayıt gerekmez
    public static List<SimilarReportDto> SimilarReports(Report root, IEnumerable<Report> linked)
    {
        var rootEmbeddings = root.Images
            .Select(image => image.Embedding)
            .OfType<float[]>()
            .ToList();

        return linked
            .OrderBy(report => report.CreatedAt)
            .Select(report =>
            {
                var similarity = ReportService.MaxSimilarity(report.Images.Select(image => image.Embedding).ToList(), rootEmbeddings);

                return new SimilarReportDto
                {
                    Id = report.Id,
                    Title = report.Title,
                    Status = ReportService.DisplayedStatus(report.Status, root.Status).ToString(),
                    CreatedAt = report.CreatedAt,
                    DistanceMeters = (int)Math.Round(ReportService.DistanceMeters(report.Location, root.Location)),
                    Similarity = similarity == null ? null : Math.Round(Math.Clamp(similarity.Value, 0, 1), 2)
                };
            })
            .ToList();
    }
}
