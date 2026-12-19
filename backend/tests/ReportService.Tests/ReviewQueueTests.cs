using ReportService.DTOs;
using ReportService.Models;
using ReportService.Services;

namespace ReportService.Tests;

public class ReviewQueueTests
{
    private static readonly DateTime Now = new(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);

    private static Report Report(ReportStatus status = ReportStatus.Pending, int ageDays = 0)
        => new() { Status = status, CreatedAt = Now.AddDays(-ageDays) };

    private static RoutingDto Routing(string state) => new() { State = state };

    private static List<string> Codes(Report report, string state, ReportInfoRequest? info = null, bool duplicate = false)
        => ReviewQueue.Reasons(report, Routing(state), info, duplicate, Now).Select(reason => reason.Code).ToList();

    [Fact]
    public void FreshProposedReport_IsNotInQueue()
    {
        Assert.Empty(Codes(Report(), "Proposed"));
    }

    [Fact]
    public void Unrouted_And_AllRejected()
    {
        Assert.Equal(new[] { "Unrouted" }, Codes(Report(), "Unrouted"));
        Assert.Equal(new[] { "AllRejected" }, Codes(Report(), "Rejected"));
    }

    [Fact]
    public void ProposedForMoreThanThreeDays_IsWaitingLong()
    {
        Assert.Empty(Codes(Report(ageDays: 2), "Proposed"));
        Assert.Equal(new[] { "WaitingLong" }, Codes(Report(ageDays: 4), "Proposed"));
    }

    [Fact]
    public void OpenInfoRequest_IsAwaitingInfo_EvenWhenInProgress()
    {
        var open = new ReportInfoRequest();

        Assert.Equal(new[] { "AwaitingInfo" }, Codes(Report(ReportStatus.InProgress), "Accepted", open));
    }

    [Fact]
    public void AnsweredInfoRequest_OnlyWhilePending()
    {
        var answered = new ReportInfoRequest { Answer = "tamam", AnsweredAt = Now };

        Assert.Equal(new[] { "InfoAnswered" }, Codes(Report(), "Proposed", answered));
        Assert.Empty(Codes(Report(ReportStatus.InProgress), "Accepted", answered));
    }

    [Fact]
    public void PossibleDuplicate_OnlyWhilePending()
    {
        Assert.Equal(new[] { "PossibleDuplicate" }, Codes(Report(), "Proposed", duplicate: true));
        Assert.Empty(Codes(Report(ReportStatus.InProgress), "Accepted", duplicate: true));
    }

    [Fact]
    public void AcceptedReport_IsNotInQueue()
    {
        Assert.Empty(Codes(Report(ReportStatus.InProgress, ageDays: 10), "Accepted"));
    }

    [Fact]
    public void Resolved_IsNeverInQueue()
    {
        Assert.Empty(Codes(Report(ReportStatus.Resolved), "Unrouted", new ReportInfoRequest(), duplicate: true));
    }

    [Fact]
    public void SeveralReasons_AreAllListed()
    {
        Assert.Equal(
            new[] { "AllRejected", "AwaitingInfo", "PossibleDuplicate" },
            Codes(Report(ageDays: 5), "Rejected", new ReportInfoRequest(), duplicate: true));
    }
}
