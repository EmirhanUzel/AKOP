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
    // İhbar işlemlerini birim yapar: varsayılan kullanıcı ihbarların aday olduğu birim
    private static readonly Reviewer Ankara = new("user-1", Guid.NewGuid(), "ankara", "Çankaya Belediyesi", Guid.NewGuid());
    private static readonly Reviewer AnkaraManager = Ankara with { DepartmentId = null };

    private readonly FakeReportRepository _repository = new();
    private readonly FakeRoutingClient _routing = new(Ankara);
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
        Assert.Equal(linked.Id, Assert.Single(_routing.Rerouted).ReportId);
        Assert.False(_routing.Rerouted[0].ReopenRejected);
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

    [Fact]
    public async Task ChangeCategory_UpdatesGroup_ReroutesRoot_KeepsSharedAnswers()
    {
        var root = Add("WASTE");
        root.SubcategoryCode = null;
        root.Answers = "{\"SAFETY_RISK\":\"NONE\",\"WASTE_AMOUNT\":\"LARGE\"}";
        var linked = Add("WASTE", rootId: root.Id);

        var result = await _service.ChangeCategoryAsync(root.Id, "ROAD_DAMAGE", "POTHOLE", Ankara);

        Assert.Equal(2, result.UpdatedReportCount);
        Assert.Equal("ROAD_DAMAGE", root.CategoryCode);
        Assert.Equal("POTHOLE", root.SubcategoryCode);
        Assert.Equal("ROAD_DAMAGE", linked.CategoryCode);
        var reroute = Assert.Single(_routing.Rerouted);
        Assert.Equal((root.Id, "ROAD_DAMAGE", true), reroute);
        Assert.Equal(2, _repository.CategoryChanges.Count);
        Assert.Equal("WASTE", _repository.CategoryChanges[0].FromCategoryCode);
        Assert.Equal(ReportReviewService.KeepValidAnswers(
            "{\"SAFETY_RISK\":\"NONE\",\"WASTE_AMOUNT\":\"LARGE\"}", "ROAD_DAMAGE"), root.Answers);
    }

    [Fact]
    public void KeepValidAnswers_DropsQuestionsOfOldCategory()
    {
        var questions = ReportService.Constants.ReportQuestions.For("ROAD_DAMAGE");
        var shared = questions.First();
        var json = $"{{\"{shared.Code}\":\"{shared.Options.First().Code}\",\"NOT_A_QUESTION\":\"X\"}}";

        var kept = ReportReviewService.KeepValidAnswers(json, "ROAD_DAMAGE");

        Assert.Contains(shared.Code, kept);
        Assert.DoesNotContain("NOT_A_QUESTION", kept);
        Assert.Null(ReportReviewService.KeepValidAnswers("{\"NOT_A_QUESTION\":\"X\"}", "ROAD_DAMAGE"));
    }

    [Fact]
    public async Task ChangeCategory_LinkedReport_Is400()
    {
        var root = Add("WASTE");
        var linked = Add("WASTE", rootId: root.Id);

        await Assert.ThrowsAsync<ArgumentException>(() => _service.ChangeCategoryAsync(linked.Id, "ROAD_DAMAGE", null, Ankara));
    }

    [Theory]
    [InlineData("NOT_A_CATEGORY", null)]
    [InlineData("ROAD_DAMAGE", "OVERFLOWING_BIN")]
    [InlineData("WASTE", null)]
    public async Task ChangeCategory_InvalidOrSame_Is400(string category, string? subcategory)
    {
        var report = Add("WASTE");

        await Assert.ThrowsAsync<ArgumentException>(() => _service.ChangeCategoryAsync(report.Id, category, subcategory, Ankara));
        Assert.Empty(_routing.Rerouted);
    }

    [Fact]
    public async Task ChangeCategory_Accepted_Is409_NothingChanges()
    {
        var report = Add("WASTE");
        _routing.RerouteConflict = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ChangeCategoryAsync(report.Id, "ROAD_DAMAGE", null, Ankara));
        Assert.Equal("WASTE", report.CategoryCode);
        Assert.Equal(0, _repository.Saves);
    }

    [Fact]
    public async Task ChangeCategory_Resolved_Is409()
    {
        var report = Add("WASTE", status: ReportStatus.Resolved);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ChangeCategoryAsync(report.Id, "ROAD_DAMAGE", null, Ankara));
    }

    [Fact]
    public async Task ChangeCategory_OtherCity_IsNotFound()
    {
        var report = Add("WASTE", city: "İzmir");

        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.ChangeCategoryAsync(report.Id, "ROAD_DAMAGE", null, Ankara));
    }

    [Fact]
    public async Task Reroute_Root_KeepsRejections()
    {
        var report = Add();

        var routing = await _service.RerouteAsync(report.Id, Ankara);

        Assert.Equal("Proposed", routing.State);
        Assert.Equal((report.Id, "ROAD_DAMAGE", false), Assert.Single(_routing.Rerouted));
    }

    [Fact]
    public async Task Reroute_LinkedOrResolved_IsRejected()
    {
        var root = Add();
        var linked = Add(rootId: root.Id);
        var resolved = Add(status: ReportStatus.Resolved);

        await Assert.ThrowsAsync<ArgumentException>(() => _service.RerouteAsync(linked.Id, Ankara));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RerouteAsync(resolved.Id, Ankara));
        Assert.Empty(_routing.Rerouted);
    }

    [Fact]
    public async Task Resolve_AcceptedByOwnOrganization_ResolvesWholeGroup()
    {
        var root = Add(status: ReportStatus.InProgress);
        var linked = Add(rootId: root.Id, status: ReportStatus.Pending);
        var other = Add(status: ReportStatus.InProgress);
        _routing.AcceptedBy = Ankara.OrganizationId;

        var result = await _service.ResolveAsync(root.Id, Ankara);

        Assert.Equal("Resolved", result.Status);
        Assert.Equal(ReportStatus.Resolved, root.Status);
        Assert.Equal(ReportStatus.Resolved, linked.Status);
        Assert.Equal(ReportStatus.InProgress, other.Status);
        Assert.Equal(1, _repository.Saves);
    }

    [Fact]
    public async Task Resolve_AcceptedByAnotherOrganization_IsForbidden()
    {
        var report = Add(status: ReportStatus.InProgress);
        _routing.AcceptedBy = Guid.NewGuid();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.ResolveAsync(report.Id, Ankara));
        Assert.Equal(ReportStatus.InProgress, report.Status);
    }

    [Theory]
    [InlineData(ReportStatus.Pending)]
    [InlineData(ReportStatus.Resolved)]
    public async Task Resolve_NotInProgress_IsConflict(ReportStatus status)
    {
        var report = Add(status: status);
        _routing.AcceptedBy = Ankara.OrganizationId;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ResolveAsync(report.Id, Ankara));
        Assert.Equal(0, _repository.Saves);
    }

    [Fact]
    public async Task Resolve_LinkedOrOtherCity_IsRejected()
    {
        var root = Add(status: ReportStatus.InProgress);
        var linked = Add(rootId: root.Id, status: ReportStatus.InProgress);
        var izmir = Add(city: "İzmir", status: ReportStatus.InProgress);
        _routing.AcceptedBy = Ankara.OrganizationId;

        await Assert.ThrowsAsync<ArgumentException>(() => _service.ResolveAsync(linked.Id, Ankara));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.ResolveAsync(izmir.Id, Ankara));
    }

    [Fact]
    public async Task Resolve_RoutingDown_DoesNotResolve()
    {
        var report = Add(status: ReportStatus.InProgress);
        _routing.CandidatesFail = true;

        await Assert.ThrowsAsync<HttpRequestException>(() => _service.ResolveAsync(report.Id, Ankara));
        Assert.Equal(ReportStatus.InProgress, report.Status);
    }

    // Birim yetkisi: ihbar işlemleri birimin; kurum hesabı yalnızca dağıtır
    [Fact]
    public async Task Actions_ByOrganizationManager_AreForbidden()
    {
        var source = Add();
        var target = Add();
        var accepted = Add(status: ReportStatus.InProgress);
        _routing.AcceptedBy = Ankara.OrganizationId;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.MergeAsync(source.Id, target.Id, AnkaraManager));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _service.ChangeCategoryAsync(source.Id, "LIGHTING", null, AnkaraManager));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.ResolveAsync(accepted.Id, AnkaraManager));
        Assert.Equal(0, _repository.Saves);
    }

    [Fact]
    public async Task Actions_OnAnotherDepartmentsReport_AreNotFound()
    {
        var source = Add();
        var target = Add();
        _routing.OtherDepartment = true;

        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.MergeAsync(source.Id, target.Id, Ankara));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.ChangeCategoryAsync(source.Id, "LIGHTING", null, Ankara));
        Assert.Empty(_routing.Withdrawn);
        Assert.Empty(_routing.Rerouted);
    }

    [Fact]
    public async Task Resolve_AcceptedByAnotherDepartmentOfSameOrganization_IsForbidden()
    {
        var report = Add(status: ReportStatus.InProgress);
        _routing.AcceptedBy = Ankara.OrganizationId;
        _routing.OtherDepartment = true;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.ResolveAsync(report.Id, Ankara));
        Assert.Equal(ReportStatus.InProgress, report.Status);
    }

    [Fact]
    public async Task Assign_SendsDepartmentToRouting()
    {
        var report = Add();
        var park = new DepartmentInfo(Guid.NewGuid(), "Park ve Bahçeler Müdürlüğü");

        await _service.AssignAsync(report.Id, park, AnkaraManager);

        Assert.Equal((report.Id, park.Id), Assert.Single(_routing.Assigned));
    }

    [Fact]
    public async Task Assign_LinkedResolvedOrOtherCity_IsRejected()
    {
        var root = Add();
        var linked = Add(rootId: root.Id);
        var resolved = Add(status: ReportStatus.Resolved);
        var izmir = Add(city: "İzmir");
        var park = new DepartmentInfo(Guid.NewGuid(), "Park ve Bahçeler Müdürlüğü");

        await Assert.ThrowsAsync<ArgumentException>(() => _service.AssignAsync(linked.Id, park, AnkaraManager));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.AssignAsync(resolved.Id, park, AnkaraManager));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.AssignAsync(izmir.Id, park, AnkaraManager));
        Assert.Empty(_routing.Assigned);
    }

    [Fact]
    public async Task Assign_AfterAnotherOrganizationAccepted_IsConflict()
    {
        var report = Add();
        _routing.AcceptedBy = Guid.NewGuid();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.AssignAsync(report.Id, new DepartmentInfo(Guid.NewGuid(), "Fen İşleri"), AnkaraManager));
    }

    [Fact]
    public async Task ResolveByWorkOrder_AcceptingDepartment_ResolvesGroup_AndIsIdempotent()
    {
        var root = Add(status: ReportStatus.InProgress);
        var linked = Add(rootId: root.Id, status: ReportStatus.InProgress);
        _routing.AcceptedBy = Ankara.OrganizationId;

        await _service.ResolveByWorkOrderAsync(root.Id, Ankara.OrganizationId, Ankara.DepartmentId!.Value);
        var again = await _service.ResolveByWorkOrderAsync(root.Id, Ankara.OrganizationId, Ankara.DepartmentId!.Value);

        Assert.Equal("Resolved", again.Status);
        Assert.Equal(ReportStatus.Resolved, linked.Status);
        Assert.Equal(1, _repository.Saves);
    }

    [Fact]
    public async Task ResolveByWorkOrder_OtherDepartmentOrPending_IsRejected()
    {
        var report = Add(status: ReportStatus.InProgress);
        var pending = Add();
        _routing.AcceptedBy = Ankara.OrganizationId;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _service.ResolveByWorkOrderAsync(report.Id, Ankara.OrganizationId, Guid.NewGuid()));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.ResolveByWorkOrderAsync(pending.Id, Ankara.OrganizationId, Ankara.DepartmentId!.Value));
        Assert.Equal(ReportStatus.InProgress, report.Status);
    }

    internal class FakeRoutingClient : IRoutingClient
    {
        private readonly Reviewer _department;

        public FakeRoutingClient(Reviewer department)
        {
            _department = department;
        }

        // true: ihbarın adayı başka birim (bu birime düşmemiş)
        public bool OtherDepartment { get; set; }
        public bool CandidatesFail { get; set; }
        public List<(Guid ReportId, Guid DepartmentId)> Assigned { get; } = new();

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

        public List<(Guid ReportId, string? Category, bool ReopenRejected)> Rerouted { get; } = new();
        public bool RerouteConflict { get; set; }

        public Task<RoutingDto> RerouteAsync(
            Guid reportId, string? categoryCode, string? city, string? district, bool reopenRejected, string byUserId)
        {
            if (RerouteConflict)
            {
                throw new InvalidOperationException("Bu ihbarı X üstlendi.");
            }

            if (RouteFails)
            {
                throw new HttpRequestException("kapalı");
            }

            Rerouted.Add((reportId, categoryCode, reopenRejected));
            return Task.FromResult(new RoutingDto { State = "Proposed" });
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

        public Guid? AcceptedBy { get; set; }

        public Task<Dictionary<Guid, RouteCandidates>> GetCandidatesAsync(IReadOnlyCollection<Guid> reportIds)
        {
            if (CandidatesFail)
            {
                throw new HttpRequestException("kapalı");
            }

            var departmentId = OtherDepartment ? Guid.NewGuid() : _department.DepartmentId!.Value;
            var ours = AcceptedBy == _department.OrganizationId;

            return Task.FromResult(reportIds.ToDictionary(id => id, _ => new RouteCandidates(
                new List<RouteCandidate> { new(_department.OrganizationId, departmentId, ours ? "Accepted" : "Proposed") },
                AcceptedBy,
                ours ? departmentId : AcceptedBy == null ? null : Guid.NewGuid())));
        }

        public Task<RoutingDto> AssignAsync(
            Guid reportId, Guid organizationId, string organizationName, Guid departmentId, string departmentName, string byUserId)
        {
            if (AcceptedBy != null)
            {
                throw new InvalidOperationException("Bu ihbarı X üstlendi.");
            }

            Assigned.Add((reportId, departmentId));
            return Task.FromResult(new RoutingDto { State = "Proposed" });
        }
    }

    // Yalnızca inceleme servisinin kullandığı üyeler; gerisi testte çağrılmaz
    internal class FakeReportRepository : IReportRepository
    {
        public List<Report> Reports { get; } = new();
        public List<ReportLinkEvent> Events { get; } = new();
        public int Saves { get; private set; }

        public Task<Report?> GetForUpdateAsync(Guid reportId) => Task.FromResult(Reports.FirstOrDefault(r => r.Id == reportId));
        public Task<List<Report>> GetLinkedForUpdateAsync(Guid rootReportId) => Task.FromResult(Reports.Where(r => r.DuplicateOfReportId == rootReportId).ToList());
        public Task<List<Report>> GetLinkedWithImagesAsync(IReadOnlyCollection<Guid> rootReportIds) => Task.FromResult(Reports.Where(r => r.DuplicateOfReportId != null && rootReportIds.Contains(r.DuplicateOfReportId.Value)).ToList());
        public Task<int> CountLinkedAsync(Guid rootReportId) => Task.FromResult(Reports.Count(r => r.DuplicateOfReportId == rootReportId));
        public Task<Dictionary<Guid, int>> CountReportersAsync(IReadOnlyCollection<Guid> rootReportIds) => Task.FromResult(rootReportIds.ToDictionary(id => id, _ => 1));
        public void AddLinkEvent(ReportLinkEvent linkEvent) => Events.Add(linkEvent);
        public List<ReportCategoryChange> CategoryChanges { get; } = new();
        public void AddCategoryChange(ReportCategoryChange change) => CategoryChanges.Add(change);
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
        public Task<Dictionary<Guid, int>> CountLinkedAsync(IReadOnlyCollection<Guid> rootReportIds) => Task.FromResult(rootReportIds.ToDictionary(id => id, id => Reports.Count(r => r.DuplicateOfReportId == id)));
        public Task<Dictionary<Guid, Report>> GetByIdsAsync(IReadOnlyCollection<Guid> reportIds) => throw new NotSupportedException();
        public Task<List<float[]>> GetGroupEmbeddingsAsync(Guid rootReportId) => throw new NotSupportedException();
        public Task<List<Report>> GetRootsWithCityAsync() => throw new NotSupportedException();
        public Task<Report?> GetWithImagesAsync(Guid reportId) => GetByIdAsync(reportId);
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
