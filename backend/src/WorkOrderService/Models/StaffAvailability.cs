namespace WorkOrderService.Models;

// Kişi iş alabilir mi: müsaitlik (elle durum + izinler) ve kapasite (açık iş emri sayısı).
// Saf kurallar; veritabanına dokunmaz. Atamada ve "kime atayayım" listesinde aynı kurallar kullanılır
public static class StaffAvailability
{
    // Neden iş alamadığı; iş alabiliyorsa null
    public static string? WhyUnavailable(TeamMember member, IEnumerable<StaffLeave> leaves, DateTime now)
    {
        if (!member.Team.IsActive)
        {
            return "Ekip pasif.";
        }

        if (member.Status == MemberStatus.Unavailable)
        {
            return string.IsNullOrWhiteSpace(member.StatusNote) ? "Şu an müsait değil." : member.StatusNote;
        }

        var leave = CurrentLeave(member.UserId, leaves, now);

        if (leave != null)
        {
            return $"İzinli ({leave.EndsAt:dd.MM.yyyy HH:mm} tarihine kadar).";
        }

        return null;
    }

    // Şu an süren izin; aralık başı dahil, sonu hariç
    public static StaffLeave? CurrentLeave(string userId, IEnumerable<StaffLeave> leaves, DateTime now)
    {
        return leaves
            .Where(leave => leave.UserId == userId && leave.StartsAt <= now && now < leave.EndsAt)
            .OrderBy(leave => leave.EndsAt)
            .LastOrDefault();
    }

    // Açık iş emri: kapanmamış olan (Created, Assigned, InProgress, OnHold)
    public static bool HasCapacity(TeamMember member, int openWorkOrders)
    {
        return openWorkOrders < member.MaxOpenWorkOrders;
    }

    // İki izin çakışıyor mu; aynı kişiye üst üste izin girilmesin
    public static bool Overlaps(StaffLeave leave, DateTime startsAt, DateTime endsAt)
    {
        return leave.StartsAt < endsAt && startsAt < leave.EndsAt;
    }
}
