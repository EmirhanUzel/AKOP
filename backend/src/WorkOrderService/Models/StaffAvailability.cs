namespace WorkOrderService.Models;

// Kişi iş alabilir mi: müsaitlik (elle durum + izinler) ve kapasite (açık iş emri sayısı).
// Saf kurallar; veritabanına dokunmaz. Atamada ve "kime atayayım" listesinde aynı kurallar kullanılır
public static class StaffAvailability
{
    // Mesajlardaki saat Türkiye saatiyle yazılır; veritabanında UTC durur
    private static readonly TimeZoneInfo Turkey = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    private static DateTime TurkeyTime(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Turkey);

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
            return $"İzinli ({TurkeyTime(leave.EndsAt):dd.MM.yyyy HH:mm} tarihine kadar).";
        }

        return null;
    }

    // Atama ve "kime atayayım" listesi için tek karar: kişi şu an yeni iş alabilir mi.
    // Ekipte olmayan personel için yalnızca izin ve varsayılan kapasite uygulanır
    public static string? WhyCannotTakeWork(
        TeamMember? member, string userId, IEnumerable<StaffLeave> leaves, int openWorkOrders, DateTime now)
    {
        if (member != null)
        {
            var reason = WhyUnavailable(member, leaves, now);

            if (reason != null)
            {
                return reason;
            }
        }
        else
        {
            var leave = CurrentLeave(userId, leaves, now);

            if (leave != null)
            {
                return $"İzinli ({TurkeyTime(leave.EndsAt):dd.MM.yyyy HH:mm} tarihine kadar).";
            }
        }

        var limit = member?.MaxOpenWorkOrders ?? TeamMember.DefaultMaxOpenWorkOrders;

        return openWorkOrders < limit ? null : $"Kapasitesi dolu ({openWorkOrders}/{limit} açık iş).";
    }

    // Ekip şu an mesaide mi (Türkiye saatiyle). Gece vardiyasında gece yarısından sonraki saatler önceki güne sayılır
    public static bool IsWorkingTime(FieldTeam team, DateTime utcNow)
    {
        var local = TurkeyTime(utcNow);
        var time = TimeOnly.FromDateTime(local);
        var start = team.WorkStartsAt;
        var end = team.WorkEndsAt;

        if (start < end)
        {
            return WorksOn(team, local.DayOfWeek) && time >= start && time < end;
        }

        // Gece vardiyası: başladığı gün start'tan sonra ya da ertesi gün end'den önce
        return (WorksOn(team, local.DayOfWeek) && time >= start)
            || (WorksOn(team, local.AddDays(-1).DayOfWeek) && time < end);
    }

    // ISO gün numarası: 1 Pazartesi … 7 Pazar
    public static int IsoDay(DayOfWeek day) => day == DayOfWeek.Sunday ? 7 : (int)day;

    public static bool WorksOn(FieldTeam team, DayOfWeek day) => (team.WorkDays & (1 << (IsoDay(day) - 1))) != 0;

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
