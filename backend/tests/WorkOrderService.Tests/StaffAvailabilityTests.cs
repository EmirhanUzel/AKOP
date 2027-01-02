using WorkOrderService.Models;

namespace WorkOrderService.Tests;

public class StaffAvailabilityTests
{
    private static readonly DateTime Now = new(2027, 1, 5, 10, 0, 0, DateTimeKind.Utc);

    private static TeamMember Member(bool teamActive = true, MemberStatus status = MemberStatus.Available, string? note = null)
    {
        return new TeamMember
        {
            UserId = "ali",
            Name = "Ali Yılmaz",
            Status = status,
            StatusNote = note,
            Team = new FieldTeam { Name = "Asfalt Ekibi 1", IsActive = teamActive }
        };
    }

    private static StaffLeave Leave(DateTime startsAt, DateTime endsAt, string userId = "ali")
        => new() { UserId = userId, StartsAt = startsAt, EndsAt = endsAt, Reason = "Yıllık izin" };

    [Fact]
    public void AvailableMember_WithoutLeave_CanTakeWork()
    {
        Assert.Null(StaffAvailability.WhyUnavailable(Member(), Array.Empty<StaffLeave>(), Now));
    }

    [Fact]
    public void InactiveTeam_IsUnavailable()
    {
        Assert.Equal("Ekip pasif.", StaffAvailability.WhyUnavailable(Member(teamActive: false), Array.Empty<StaffLeave>(), Now));
    }

    [Fact]
    public void ManualStatus_ShowsNote()
    {
        var member = Member(status: MemberStatus.Unavailable, note: "Aracı serviste");

        Assert.Equal("Aracı serviste", StaffAvailability.WhyUnavailable(member, Array.Empty<StaffLeave>(), Now));
        Assert.Equal("Şu an müsait değil.",
            StaffAvailability.WhyUnavailable(Member(status: MemberStatus.Unavailable), Array.Empty<StaffLeave>(), Now));
    }

    [Fact]
    public void LeaveCoveringNow_IsUnavailable_WithEndDate()
    {
        var leaves = new[] { Leave(Now.AddDays(-1), Now.AddDays(2)) };

        // 10:00 UTC = 13:00 Türkiye
        Assert.Equal("İzinli (07.01.2027 13:00 tarihine kadar).", StaffAvailability.WhyUnavailable(Member(), leaves, Now));
    }

    [Fact]
    public void LeaveRange_StartIncluded_EndExcluded()
    {
        Assert.NotNull(StaffAvailability.CurrentLeave("ali", new[] { Leave(Now, Now.AddHours(8)) }, Now));
        Assert.Null(StaffAvailability.CurrentLeave("ali", new[] { Leave(Now.AddDays(-1), Now) }, Now));
    }

    [Fact]
    public void PastFutureOrSomeoneElsesLeave_DoesNotCount()
    {
        var leaves = new[]
        {
            Leave(Now.AddDays(-5), Now.AddDays(-3)),
            Leave(Now.AddDays(3), Now.AddDays(5)),
            Leave(Now.AddDays(-1), Now.AddDays(1), userId: "veli")
        };

        Assert.Null(StaffAvailability.WhyUnavailable(Member(), leaves, Now));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    [InlineData(7, false)]
    public void Capacity_DefaultIsFiveOpenWorkOrders(int open, bool hasRoom)
    {
        Assert.Equal(hasRoom, StaffAvailability.HasCapacity(Member(), open));
    }

    [Fact]
    public void Capacity_UsesMembersOwnLimit()
    {
        var member = Member();
        member.MaxOpenWorkOrders = 2;

        Assert.True(StaffAvailability.HasCapacity(member, 1));
        Assert.False(StaffAvailability.HasCapacity(member, 2));
    }

    [Theory]
    [InlineData(-2, 1, true)]   // mevcut iznin ortasına giren
    [InlineData(-5, -3, false)] // önce biten
    [InlineData(2, 4, false)]   // mevcut izin bitince başlayan (bitiş hariç)
    [InlineData(-3, -1, true)]  // mevcut izin başlarken süren
    [InlineData(-3, -2, false)] // tam mevcut izin başlarken biten (bitiş hariç)
    public void Overlaps_ChecksHalfOpenRanges(int startDay, int endDay, bool overlaps)
    {
        var existing = Leave(Now.AddDays(-2), Now.AddDays(2));

        Assert.Equal(overlaps, StaffAvailability.Overlaps(existing, Now.AddDays(startDay), Now.AddDays(endDay)));
    }

    private static FieldTeam Hours(string start, string end, int days = FieldTeam.WeekdaysMask)
        => new() { WorkDays = days, WorkStartsAt = TimeOnly.Parse(start), WorkEndsAt = TimeOnly.Parse(end) };

    // Saatler UTC; Türkiye UTC+3. 5 Ocak 2027 Salı
    [Theory]
    [InlineData("2027-01-05T06:00:00Z", true)]   // 09:00 Salı
    [InlineData("2027-01-05T04:59:00Z", false)]  // 07:59
    [InlineData("2027-01-05T14:00:00Z", false)]  // 17:00 (bitiş hariç)
    [InlineData("2027-01-09T08:00:00Z", false)]  // 11:00 Cumartesi
    public void WorkingTime_DayShift(string utc, bool working)
    {
        Assert.Equal(working, StaffAvailability.IsWorkingTime(Hours("08:00", "17:00"), DateTime.Parse(utc).ToUniversalTime()));
    }

    [Theory]
    [InlineData("2027-01-05T20:00:00Z", true)]   // 23:00 Salı
    [InlineData("2027-01-06T02:00:00Z", true)]   // 05:00 Çarşamba, Salı vardiyası
    [InlineData("2027-01-06T03:00:00Z", false)]  // 06:00 (bitiş hariç)
    [InlineData("2027-01-09T20:00:00Z", false)]  // 23:00 Cumartesi
    [InlineData("2027-01-10T02:00:00Z", false)]  // 05:00 Pazar (Cumartesi vardiyası yok)
    public void WorkingTime_NightShift(string utc, bool working)
    {
        Assert.Equal(working, StaffAvailability.IsWorkingTime(Hours("22:00", "06:00"), DateTime.Parse(utc).ToUniversalTime()));
    }
}
