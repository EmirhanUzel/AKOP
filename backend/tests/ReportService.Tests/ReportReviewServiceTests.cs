using Microsoft.Extensions.Logging.Abstractions;

using NetTopologySuite.Geometries;

using ReportService.Clients;
using ReportService.DTOs;
using ReportService.Models;
using ReportService.Repositories;
using ReportService.Services;

namespace ReportService.Tests;

public class ReportReviewServiceTests
{
    private static readonly Reviewer Ankara = new("user-1", Guid.NewGuid(), "ankara");

    private readonly FakeReportRepository _repository = new();
    private readonly FakeRoutingClient _routing = new();
    private readonly ReportReviewService _service;

    public ReportReviewServiceTests()
    {
        _service = new ReportReviewService(_repository, _routing, NullLogger<ReportReviewService>.Instance);
    }

    private Report Add(string category = "ROAD_DAMAGE", string city = "Ankara", Guid? rootId = null,
        ReportStatus status = ReportStatus.Pending)
    {
        var report = new Report { CategoryCode = category, City = city, DuplicateOfReportId = rootId, Status = status };
        _repository.Reports.Add(report);
        return report;
    }

    [Fact]
    public async Task Merge_RootWithChildren_MovesWholeGroupToTargetRoot()
    {
        var target = Add();
        var source = Add();
        var child = Add(rootId: source.Id);

        var result = await _service.MergeAsync(source.Id, target.Id, Ankara);

        Assert.Equal(target.Id, result.RootReportId);
        Assert.Equal(3, result.ReportCount);
        Assert.Equal(target.Id, source.DuplicateOfReportId);
        Assert.Equal(target.Id, child.DuplicateOfReportId);
        Assert.Equal(new[] { source.Id }, _routing.Withdrawn);
        Assert.Equal(2, _repository.Events.Count);
        Assert.All(_repository.Events, e => Assert.Equal(ReportLinkAction.Merged, e.Action));
        Assert.Equal(1, _repository.Saves);
    }

    [Fact]
    public async Task Merge_IntoLinkedReport_UsesItsRoot_NoChain()
    {
        var root = Add();
        var linked = Add(rootId: root.Id);
        var source = Add();

        var result = await _service.MergeAsync(source.Id, linked.Id, Ankara);

        Assert.Equal(root.Id, result.RootReportId);
        Assert.Equal(root.Id, source.DuplicateOfReportId);
    }

    [Fact]
    public async Task Merge_SameGroup_Is409()
    {
        var root = Add();
        var linked = Add(rootId: root.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.MergeAsync(linked.Id, root.Id, Ankara));
        Assert.Empty(_routing.Withdrawn);
    }

    [Fact]
    public async Task Merge_ResolvedTarget_Is409()
    {
        var target = Add(status: ReportStatus.Resolved);
        var source = Add();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.MergeAsync(source.Id, target.Id, Ankara));
    }

    [Fact]
    public async Task Merge_DifferentCategory_Is400()
    {
        var target = Add("WASTE");
        var source = Add("ROAD_DAMAGE");

        await Assert.ThrowsAsync<ArgumentException>(() => _service.MergeAsync(source.Id, target.Id, Ankara));
    }

    [Fact]
    public async Task Merge_ReportInOtherCity_IsNotFound()
    {
        var target = Add(city: "İzmir");
        var source = Add();

        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.MergeAsync(source.Id, target.Id, Ankara));
    }

    [Fact]
    public async Task Merge_AcceptedReport_Is409_AndNothingChanges()
    {
        var target = Add();
        var source = Add();
        _routing.WithdrawConflict = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.MergeAsync(source.Id, target.Id, Ankara));
        Assert.Null(source.DuplicateOfReportId);
        Assert.Equal(0, _repository.Saves);
    }

    [Fact]
    public async Task Unlink_LinkedReport_BecomesRoot_AndIsRouted()
    {
        var root = Add();
        var linked = Add(rootId: root.Id);

        var result = await _service.UnlinkAsync(linked.Id, Ankara);

        Assert.Equal(linked.Id, result.RootReportId);
        Assert.Equal(1, result.ReportCount);
        Assert.Null(linked.DuplicateOfReportId);
        Assert.Equal(new[] { linked.Id }, _routing.Routed);
        Assert.Equal(ReportLinkAction.Unlinked, Assert.Single(_repository.Events).Action);
    }

    [Fact]
    public async Task Unlink_Root_Is400()
    {
        var root = Add();

        await Assert.ThrowsAsync<ArgumentException>(() => _service.UnlinkAsync(root.Id, Ankara));
    }

    [Fact]
    public async Task Unlink_StillSucceedsWhenRoutingIsDown()
    {
        var root = Add();
        var linked = Add(rootId: root.Id);
        _routing.RouteFails = true;

        await _service.UnlinkAsync(linked.Id, Ankara);

        Assert.Null(linked.DuplicateOfReportId);
    }

    private class FakeRoutingClient : IRoutingClient
    {
        public List<Guid> Withdrawn { get; } = new();
        public List<Guid> Routed { get; } = new();
        public bool WithdrawConflict { get; set; }
        public bool RouteFails { get; set; }

        public Task WithdrawAsync(Guid reportId)
        {
            if (WithdrawConflict)
            {
                throw new InvalidOperationException("Bu ihbarı X üstlendi.");
            }

            Withdrawn.Add(reportId);
            return Task.CompletedTask;
        }

        public Task<RoutingDto> RouteAsync(Guid reportId, string? categoryCode, string? city, string? district)
        {
            if (RouteFails)
            {
                throw new HttpRequestException("kapalı");
            }

            Routed.Add(reportId);
            return Task.FromResult(new RoutingDto { State = "Proposed" });
        }

        public Task<Dictionary<Guid, RoutingDto>> GetSummariesAsync(IReadOnlyCollection<Guid> reportIds)
            => Task.FromResult(new Dictionary<Guid, RoutingDto>());
    }

    // Yalnızca inceleme servisinin kullandığı üyeler; gerisi testte çağrılmaz
    internal class FakeReportRepository : IReportRepository
    {
        public List<Report> Reports { get; } = new();
        public List<ReportLinkEvent> Events { get; } = new();
        public int Saves { get; private set; }

        public Task<Report?> GetForUpdateAsync(Guid reportId) => Task.FromResult(Reports.FirstOrDefault(r => r.Id == reportId));
        public Task<List<Report>> GetLinkedForUpdateAsync(Guid rootReportId) => Task.FromResult(Reports.Where(r => r.DuplicateOfReportId == rootReportId).ToList());
        public Task<int> CountLinkedAsync(Guid rootReportId) => Task.FromResult(Reports.Count(r => r.DuplicateOfReportId == rootReportId));
        public void AddLinkEvent(ReportLinkEvent linkEvent) => Events.Add(linkEvent);
        public Task SaveChangesAsync()
        {
            if (FailNextSave)
            {
                FailNextSave = false;
                throw new InvalidOperationException("kayıt hatası");
            }

            Saves++;
            return Task.CompletedTask;
        }

        public Task AddAsync(Report report) => throw new NotSupportedException();
        public Task<List<Report>> GetByCitizenIdAsync(string citizenId) => throw new NotSupportedException();
        public Task<Report?> GetCitizenReportAsync(Guid reportId, string citizenId) => throw new NotSupportedException();
        public Task<ReportImage?> GetCitizenImageAsync(Guid reportId, Guid imageId, string citizenId) => throw new NotSupportedException();
        public Task<List<NearbyReport>> GetNearbyOpenAsync(Point point, double radiusMeters, string? categoryCode, int limit) => throw new NotSupportedException();
        public Task<Report?> GetByIdAsync(Guid reportId) => GetForUpdateAsync(reportId);
        public Task<Dictionary<Guid, int>> CountLinkedAsync(IReadOnlyCollection<Guid> rootReportIds) => throw new NotSupportedException();
        public Task<Dictionary<Guid, Report>> GetByIdsAsync(IReadOnlyCollection<Guid> reportIds) => throw new NotSupportedException();
        public Task<List<float[]>> GetGroupEmbeddingsAsync(Guid rootReportId) => throw new NotSupportedException();
        public Task<List<Report>> GetRootsWithCityAsync() => throw new NotSupportedException();
        public Task<bool> MarkInProgressAsync(Guid reportId) => throw new NotSupportedException();

        // Ek bilgi talepleri
        public List<ReportInfoRequest> InfoRequests { get; } = new();
        public List<ReportImage> Images { get; } = new();
        public bool FailNextSave { get; set; }

                public void AddInfoRequest(ReportInfoRequest infoRequest) => InfoRequests.Add(infoRequest);
        public void AddImage(ReportImage image) => Images.Add(image);
        public Task<bool> HasOpenInfoRequestAsync(Guid reportId) => Task.FromResult(InfoRequests.Any(r => r.ReportId == reportId && r.AnsweredAt == null));
        public Task<List<ReportInfoRequest>> GetInfoRequestsAsync(IReadOnlyCollection<Guid> reportIds) => Task.FromResult(InfoRequests.Where(r => reportIds.Contains(r.ReportId)).ToList());
        public Task<ReportInfoRequest?> GetInfoRequestForUpdateAsync(Guid reportId, Guid infoRequestId) => Task.FromResult(InfoRequests.FirstOrDefault(r => r.Id == infoRequestId && r.ReportId == reportId));
        public Task<List<ReportImage>> GetInfoRequestImagesAsync(IReadOnlyCollection<Guid> infoRequestIds) => Task.FromResult(Images.Where(i => i.InfoRequestId != null && infoRequestIds.Contains(i.InfoRequestId.Value)).ToList());
        public Task<ReportImage?> GetImageAsync(Guid reportId, Guid imageId) => Task.FromResult(Images.FirstOrDefault(i => i.Id == imageId && i.ReportId == reportId));
    }
}
