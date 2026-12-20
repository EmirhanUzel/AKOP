using ReportService.DTOs;
using ReportService.Models;

namespace ReportService.Services;

// Bir ihbarın neden inceleme kuyruğunda olduğuna karar verir; veritabanı ve servis çağrısı yapmaz (test edilebilir)
public static class ReviewQueue
{
    public const int WaitingLongDays = 3;
    public const double PossibleDuplicateMeters = 100;

    public static List<ReviewReasonDto> Reasons(
        Report report,
        RoutingDto routing,
        ReportInfoRequest? latestInfoRequest,
        bool hasPossibleDuplicate,
        DateTime now)
    {
        var reasons = new List<ReviewReasonDto>();

        if (report.Status == ReportStatus.Resolved)
        {
            return reasons;
        }

        var pending = report.Status == ReportStatus.Pending;

        if (pending && routing.State == "Unrouted")
        {
            reasons.Add(Reason("Unrouted", "Kuruma yönlendirilemedi"));
        }

        if (pending && routing.State == "Rejected")
        {
            reasons.Add(Reason("AllRejected", "Tüm kurumlar reddetti"));
        }

        if (latestInfoRequest is { AnsweredAt: null })
        {
            reasons.Add(Reason("AwaitingInfo", "Vatandaştan ek bilgi bekleniyor"));
        }
        else if (pending && latestInfoRequest is { AnsweredAt: not null })
        {
            reasons.Add(Reason("InfoAnswered", "Ek bilgi yanıtlandı, karar bekliyor"));
        }

        if (pending && routing.State == "Proposed" && now - report.CreatedAt > TimeSpan.FromDays(WaitingLongDays))
        {
            reasons.Add(Reason("WaitingLong", $"{WaitingLongDays} günden uzun süredir üstlenilmedi"));
        }

        if (pending && hasPossibleDuplicate)
        {
            reasons.Add(Reason("PossibleDuplicate", "Yakında aynı kategoride başka ihbar var"));
        }

        return reasons;
    }

    private static ReviewReasonDto Reason(string code, string label)
    {
        return new ReviewReasonDto { Code = code, Label = label };
    }
}
