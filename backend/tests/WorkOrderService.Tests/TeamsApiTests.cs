using System.Net;
using System.Net.Http.Json;

using WorkOrderService.Clients;
using WorkOrderService.DTOs;

namespace WorkOrderService.Tests;

public class TeamsApiTests : IDisposable
{
    private static readonly Guid Cankaya = Guid.NewGuid();
    private static readonly Guid Fen = Guid.NewGuid();
    private static readonly Guid Temizlik = Guid.NewGuid();
    private const string Ali = "staff-ali";
    private const string Veli = "staff-veli";

    private readonly WorkOrderApiFactory _factory = new();
    private readonly HttpClient _fen;

    public TeamsApiTests()
    {
        _fen = _factory.UserClient("DepartmentManager", Cankaya, Fen);
        _factory.Routing.Default = new(Cankaya, Fen);
        _factory.Institution.Departments.Add(new DepartmentInfo(Fen, "Fen İşleri", new() { "ROAD_DAMAGE", "SIDEWALK" }));
        _factory.Institution.Departments.Add(new DepartmentInfo(Temizlik, "Temizlik İşleri", new() { "WASTE" }));
    }

    public void Dispose() => _factory.Dispose();

    private async Task<TeamResponseDto> CreateTeam(string name = "Asfalt Ekibi 1", params string[] categories)
    {
        var response = await _fen.PostAsJsonAsync("/api/Teams", new { name, categoryCodes = categories });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TeamResponseDto>())!;
    }

    private Task<HttpResponseMessage> AddMember(Guid teamId, string userId, int? max = null, HttpClient? client = null)
        => (client ?? _fen).PostAsJsonAsync($"/api/Teams/{teamId}/members", new { userId, maxOpenWorkOrders = max });

    private async Task<Guid> OpenWorkOrder()
    {
        var response = await _fen.PostAsJsonAsync("/api/WorkOrders", new { reportId = Guid.NewGuid(), title = "Çukur" });
        return (await response.Content.ReadFromJsonAsync<WorkOrderResponseDto>())!.Id;
    }

    private Task<HttpResponseMessage> Assign(Guid workOrderId, string userId)
        => _fen.PostAsJsonAsync($"/api/WorkOrders/{workOrderId}/assign", new { userId });

    private async Task<TeamResponseDto> Team(Guid teamId)
        => (await _fen.GetFromJsonAsync<TeamResponseDto>($"/api/Teams/{teamId}"))!;

    [Fact]
    public async Task CreateTeam_WithSkills_AndMember_NameFromIdentity()
    {
        var team = await CreateTeam("Asfalt Ekibi 1", "ROAD_DAMAGE");

        Assert.Equal(HttpStatusCode.OK, (await AddMember(team.Id, Ali)).StatusCode);

        var detail = await Team(team.Id);
        Assert.Equal(new[] { "ROAD_DAMAGE" }, detail.CategoryCodes);
        var member = Assert.Single(detail.Members);
        Assert.Equal("Ali Yılmaz", member.Name);
        Assert.Equal(5, member.MaxOpenWorkOrders);
        Assert.True(member.CanTakeWork);
        Assert.Equal(1, detail.AvailableMembers);
    }

    [Fact]
    public async Task CreateTeam_SkillOutsideDepartment_Is400_DuplicateName_Is409()
    {
        var response = await _fen.PostAsJsonAsync("/api/Teams", new { name = "Çöp Ekibi", categoryCodes = new[] { "WASTE" } });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("WASTE", await response.Content.ReadAsStringAsync());

        await CreateTeam("Asfalt Ekibi 1");
        var duplicate = await _fen.PostAsJsonAsync("/api/Teams", new { name = "asfalt ekibi 1" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task Member_CannotBeInTwoTeams_AndMustBeInstitutionStaff()
    {
        var first = await CreateTeam("Asfalt Ekibi 1");
        var second = await CreateTeam("Asfalt Ekibi 2");
        await AddMember(first.Id, Ali);

        var again = await AddMember(second.Id, Ali);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Contains("Asfalt Ekibi 1", await again.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, (await AddMember(second.Id, "baska-kurumdan")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AddMember(second.Id, Veli, max: 0)).StatusCode);
    }

    [Fact]
    public async Task OrganizationManager_ReadsAll_CannotChange_OtherDepartmentGets404()
    {
        var team = await CreateTeam();
        var manager = _factory.UserClient("OrgManager", Cankaya);
        var temizlik = _factory.UserClient("DepartmentManager", Cankaya, Temizlik);

        Assert.Single((await manager.GetFromJsonAsync<List<TeamResponseDto>>("/api/Teams"))!);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync("/api/Teams", new { name = "X" })).StatusCode);
        Assert.Empty((await temizlik.GetFromJsonAsync<List<TeamResponseDto>>("/api/Teams"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await temizlik.GetAsync($"/api/Teams/{team.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddMember(team.Id, Ali, client: temizlik)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.UserClient("FieldStaff", Cankaya, userId: Ali).GetAsync("/api/Teams")).StatusCode);
    }

    [Fact]
    public async Task Update_LeaderMustBeMember_SkillsReplaced_RemovingLeaderClearsIt()
    {
        var team = await CreateTeam("Asfalt Ekibi 1", "ROAD_DAMAGE");
        await AddMember(team.Id, Ali);

        var badLeader = await _fen.PutAsJsonAsync($"/api/Teams/{team.Id}",
            new { name = "Asfalt Ekibi 1", isActive = true, leaderUserId = Veli, categoryCodes = new[] { "ROAD_DAMAGE" } });
        Assert.Equal(HttpStatusCode.BadRequest, badLeader.StatusCode);

        var updated = await _fen.PutAsJsonAsync($"/api/Teams/{team.Id}",
            new { name = "Asfalt Ekibi A", isActive = true, leaderUserId = Ali, categoryCodes = new[] { "SIDEWALK" } });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var detail = await Team(team.Id);
        Assert.Equal("Asfalt Ekibi A", detail.Name);
        Assert.Equal(Ali, detail.LeaderUserId);
        Assert.Equal(new[] { "SIDEWALK" }, detail.CategoryCodes);

        await _fen.DeleteAsync($"/api/Teams/{team.Id}/members/{Ali}");
        detail = await Team(team.Id);
        Assert.Null(detail.LeaderUserId);
        Assert.Empty(detail.Members);
    }

    [Fact]
    public async Task Assign_RespectsCapacity_AndSetsTeam()
    {
        var team = await CreateTeam();
        await AddMember(team.Id, Ali, max: 2);
        var first = await OpenWorkOrder();
        var second = await OpenWorkOrder();
        var third = await OpenWorkOrder();

        Assert.Equal(HttpStatusCode.OK, (await Assign(first, Ali)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Assign(second, Ali)).StatusCode);

        var full = await Assign(third, Ali);
        Assert.Equal(HttpStatusCode.Conflict, full.StatusCode);
        Assert.Contains("ekibinin kapasitesi dolu (2/2", await full.Content.ReadAsStringAsync());

        var detail = await _fen.GetFromJsonAsync<WorkOrderResponseDto>($"/api/WorkOrders/{first}");
        Assert.Equal(team.Id, detail!.AssignedTeamId);
        var member = (await Team(team.Id)).Members.Single();
        Assert.Equal(2, member.OpenWorkOrders);
        Assert.False(member.CanTakeWork);
    }

    [Fact]
    public async Task Assign_FreesCapacity_WhenWorkOrderCloses()
    {
        var team = await CreateTeam();
        await AddMember(team.Id, Ali, max: 1);
        var first = await OpenWorkOrder();
        await Assign(first, Ali);
        await _fen.PostAsJsonAsync($"/api/WorkOrders/{first}/status", new { status = "Cancelled", note = "İhbar yanlış çıktı." });

        Assert.Equal(HttpStatusCode.OK, (await Assign(await OpenWorkOrder(), Ali)).StatusCode);
    }

    [Fact]
    public async Task Assign_UnavailableMember_OrInactiveTeam_Is409WithReason()
    {
        var team = await CreateTeam();
        await AddMember(team.Id, Ali);
        await _fen.PutAsJsonAsync($"/api/Teams/{team.Id}/members/{Ali}",
            new { maxOpenWorkOrders = 5, status = "Unavailable", statusNote = "Aracı serviste" });

        var response = await Assign(await OpenWorkOrder(), Ali);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Aracı serviste", await response.Content.ReadAsStringAsync());

        await _fen.PutAsJsonAsync($"/api/Teams/{team.Id}/members/{Ali}", new { maxOpenWorkOrders = 5, status = "Available" });
        await _fen.PutAsJsonAsync($"/api/Teams/{team.Id}", new { name = "Asfalt Ekibi 1", isActive = false });

        var inactive = await Assign(await OpenWorkOrder(), Ali);
        Assert.Equal(HttpStatusCode.Conflict, inactive.StatusCode);
        Assert.Contains("ekibi pasif", await inactive.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Assign_MemberOfAnotherDepartmentsTeam_Is400()
    {
        var temizlik = _factory.UserClient("DepartmentManager", Cankaya, Temizlik);
        var response = await temizlik.PostAsJsonAsync("/api/Teams", new { name = "Çöp Ekibi" });
        var team = (await response.Content.ReadFromJsonAsync<TeamResponseDto>())!;
        await AddMember(team.Id, Ali, client: temizlik);

        var assign = await Assign(await OpenWorkOrder(), Ali);

        Assert.Equal(HttpStatusCode.BadRequest, assign.StatusCode);
        Assert.Contains("Çöp Ekibi", await assign.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Leave_BlocksAssignment_OverlapIs409_DeleteRestores()
    {
        var team = await CreateTeam();
        await AddMember(team.Id, Ali);
        var now = DateTime.UtcNow;

        var created = await _fen.PostAsJsonAsync("/api/Teams/leaves",
            new { userId = Ali, startsAt = now.AddHours(-1), endsAt = now.AddDays(3), reason = "Yıllık izin" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var leave = (await created.Content.ReadFromJsonAsync<LeaveDto>())!;

        var overlap = await _fen.PostAsJsonAsync("/api/Teams/leaves",
            new { userId = Ali, startsAt = now.AddDays(2), endsAt = now.AddDays(4) });
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);

        var blocked = await Assign(await OpenWorkOrder(), Ali);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("İzinli", await blocked.Content.ReadAsStringAsync());

        var member = (await Team(team.Id)).Members.Single();
        Assert.Equal(leave.Id, member.CurrentLeave!.Id);
        Assert.Single((await _fen.GetFromJsonAsync<List<LeaveDto>>("/api/Teams/leaves"))!);

        Assert.Equal(HttpStatusCode.NoContent, (await _fen.DeleteAsync($"/api/Teams/leaves/{leave.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Assign(await OpenWorkOrder(), Ali)).StatusCode);
    }

    [Fact]
    public async Task Leave_InvalidRange_OrNotOwnMember_IsRejected()
    {
        var team = await CreateTeam();
        await AddMember(team.Id, Ali);
        var now = DateTime.UtcNow;

        Assert.Equal(HttpStatusCode.BadRequest, (await _fen.PostAsJsonAsync("/api/Teams/leaves",
            new { userId = Ali, startsAt = now.AddDays(2), endsAt = now.AddDays(1) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _fen.PostAsJsonAsync("/api/Teams/leaves",
            new { userId = Ali, startsAt = now.AddDays(-5), endsAt = now.AddDays(-4) })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _fen.PostAsJsonAsync("/api/Teams/leaves",
            new { userId = Veli, startsAt = now, endsAt = now.AddDays(1) })).StatusCode);
    }

    [Fact]
    public async Task List_WithCategory_PutsMatchingTeamFirst_ThenEmptiest()
    {
        var sidewalk = await CreateTeam("Kaldırım Ekibi", "SIDEWALK");
        var roadBusy = await CreateTeam("Asfalt Ekibi 1", "ROAD_DAMAGE");
        var roadFree = await CreateTeam("Asfalt Ekibi 2", "ROAD_DAMAGE");
        await AddMember(roadBusy.Id, Ali, max: 2);
        await AddMember(roadFree.Id, Veli, max: 2);
        await Assign(await OpenWorkOrder(), Ali);

        var list = (await _fen.GetFromJsonAsync<List<TeamResponseDto>>("/api/Teams?categoryCode=ROAD_DAMAGE"))!;

        Assert.Equal(new[] { roadFree.Id, roadBusy.Id, sidewalk.Id }, list.Select(team => team.Id));
        Assert.True(list[0].MatchesCategory);
        Assert.False(list[2].MatchesCategory);
        Assert.Equal(1, list[1].OpenWorkOrders);
        Assert.Equal(2, list[1].Capacity);
    }

    private HttpClient Staff(string userId) => _factory.UserClient("FieldStaff", Cankaya, userId: userId);

    private Task<HttpResponseMessage> AssignTeam(Guid workOrderId, Guid teamId, string? userId = null, HttpClient? client = null)
        => (client ?? _fen).PostAsJsonAsync($"/api/WorkOrders/{workOrderId}/assign", new { teamId, userId });

    private Task<HttpResponseMessage> MakeLeader(Guid teamId, string userId)
        => _fen.PutAsJsonAsync($"/api/Teams/{teamId}", new { name = "Asfalt Ekibi 1", isActive = true, leaderUserId = userId });

    private static async Task<HttpResponseMessage> Status(HttpClient client, Guid id, string status, string? note = null)
        => await client.PostAsJsonAsync($"/api/WorkOrders/{id}/status", new { status, note });

    private static async Task<List<WorkOrderResponseDto>> Mine(HttpClient client)
        => (await client.GetFromJsonAsync<List<WorkOrderResponseDto>>("/api/WorkOrders"))!;

    [Fact]
    public async Task AssignToTeam_WithoutPerson_IsAssigned_AndMembersSeeIt()
    {
        var team = await CreateTeam();
        await AddMember(team.Id, Ali);
        await AddMember(team.Id, Veli);
        var workOrder = await OpenWorkOrder();

        Assert.Equal(HttpStatusCode.OK, (await AssignTeam(workOrder, team.Id)).StatusCode);

        var detail = (await _fen.GetFromJsonAsync<WorkOrderResponseDto>($"/api/WorkOrders/{workOrder}"))!;
        Assert.Equal("Assigned", detail.Status);
        Assert.Equal(team.Id, detail.AssignedTeamId);
        Assert.Null(detail.AssignedToUserId);
        Assert.Single(await Mine(Staff(Ali)));
        Assert.Single(await Mine(Staff(Veli)));
        Assert.Empty(await Mine(Staff("ekipte-olmayan")));
        Assert.Equal(1, (await Team(team.Id)).UnassignedWorkOrders);
    }

    [Fact]
    public async Task MemberStartingTeamJob_ClaimsIt_OthersNoLongerSeeIt()
    {
        var team = await CreateTeam();
        await AddMember(team.Id, Ali);
        await AddMember(team.Id, Veli);
        var workOrder = await OpenWorkOrder();
        await AssignTeam(workOrder, team.Id);

        Assert.Equal(HttpStatusCode.OK, (await Status(Staff(Ali), workOrder, "InProgress")).StatusCode);

        var detail = (await _fen.GetFromJsonAsync<WorkOrderResponseDto>($"/api/WorkOrders/{workOrder}"))!;
        Assert.Equal(Ali, detail.AssignedToUserId);
        Assert.Contains(detail.Events, item => item.Note == "Ali Yılmaz üstlendi");
        Assert.Empty(await Mine(Staff(Veli)));
        Assert.Equal(HttpStatusCode.NotFound, (await Status(Staff(Veli), workOrder, "OnHold", "bekle")).StatusCode);
    }

    [Fact]
    public async Task ClaimingTeamJob_WhileOnLeave_Is409()
    {
        var team = await CreateTeam();
        await AddMember(team.Id, Ali);
        var workOrder = await OpenWorkOrder();
        await AssignTeam(workOrder, team.Id);
        var now = DateTime.UtcNow;
        await _fen.PostAsJsonAsync("/api/Teams/leaves", new { userId = Ali, startsAt = now.AddHours(-1), endsAt = now.AddDays(1) });

        var response = await Status(Staff(Ali), workOrder, "InProgress");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("İzinli", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Leader_DistributesWithinTeam_SeesAllTeamJobs_CannotMoveToOtherTeam()
    {
        var team = await CreateTeam();
        var other = await CreateTeam("Asfalt Ekibi 2");
        await AddMember(team.Id, Ali);
        await AddMember(team.Id, Veli);
        await MakeLeader(team.Id, Ali);
        var workOrder = await OpenWorkOrder();
        await AssignTeam(workOrder, team.Id);
        var leader = Staff(Ali);

        Assert.Equal(HttpStatusCode.OK, (await AssignTeam(workOrder, team.Id, Veli, leader)).StatusCode);
        Assert.Single(await Mine(leader));
        Assert.Single(await Mine(Staff(Veli)));
        Assert.Equal(HttpStatusCode.Forbidden, (await AssignTeam(workOrder, other.Id, client: leader)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await leader.PostAsJsonAsync($"/api/WorkOrders/{workOrder}/assign", new { userId = "staff-baska" })).StatusCode);
    }

    [Fact]
    public async Task PlainMember_CannotAssign_LeaderCannotTouchOtherTeamsJob()
    {
        var team = await CreateTeam();
        var other = await CreateTeam("Asfalt Ekibi 2");
        await AddMember(team.Id, Ali);
        await AddMember(other.Id, Veli);
        await MakeLeader(team.Id, Ali);
        var workOrder = await OpenWorkOrder();
        await AssignTeam(workOrder, other.Id);

        Assert.Equal(HttpStatusCode.Forbidden, (await AssignTeam(workOrder, other.Id, Veli, Staff(Veli))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AssignTeam(workOrder, team.Id, Ali, Staff(Ali))).StatusCode);
    }

    [Fact]
    public async Task AssignToTeam_EmptyOrOtherDepartmentsTeam_IsRejected_PersonMustBeInTeam()
    {
        var empty = await CreateTeam("Boş Ekip");
        var team = await CreateTeam();
        await AddMember(team.Id, Ali);
        var temizlik = _factory.UserClient("DepartmentManager", Cankaya, Temizlik);
        var foreign = (await (await temizlik.PostAsJsonAsync("/api/Teams", new { name = "Çöp Ekibi" }))
            .Content.ReadFromJsonAsync<TeamResponseDto>())!;
        var workOrder = await OpenWorkOrder();

        var noMembers = await AssignTeam(workOrder, empty.Id);
        Assert.Equal(HttpStatusCode.Conflict, noMembers.StatusCode);
        Assert.Contains("üye yok", await noMembers.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await AssignTeam(workOrder, foreign.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AssignTeam(workOrder, team.Id, Veli)).StatusCode);
    }

    [Fact]
    public async Task TeamJob_CannotStartWithoutPerson_FromDepartment_AndInProgressCannotDropPerson()
    {
        var team = await CreateTeam();
        await AddMember(team.Id, Ali);
        var workOrder = await OpenWorkOrder();
        await AssignTeam(workOrder, team.Id);

        Assert.Equal(HttpStatusCode.Conflict, (await Status(_fen, workOrder, "InProgress")).StatusCode);

        await AssignTeam(workOrder, team.Id, Ali);
        await Status(Staff(Ali), workOrder, "InProgress");
        Assert.Equal(HttpStatusCode.Conflict, (await AssignTeam(workOrder, team.Id)).StatusCode);
    }

    [Fact]
    public async Task WorkingHours_ValidatedAndReturned()
    {
        var bad = await _fen.PostAsJsonAsync("/api/Teams",
            new { name = "Gece Ekibi", workingHours = new { days = new[] { 8 }, startsAt = "22:00", endsAt = "06:00" } });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var created = await _fen.PostAsJsonAsync("/api/Teams",
            new { name = "Gece Ekibi", workingHours = new { days = new[] { 1, 2, 3 }, startsAt = "22:00", endsAt = "06:00" } });
        var team = (await created.Content.ReadFromJsonAsync<TeamResponseDto>())!;

        Assert.Equal(new[] { 1, 2, 3 }, team.WorkingHours.Days);
        Assert.Equal("22:00", team.WorkingHours.StartsAt);
        Assert.Equal("06:00", team.WorkingHours.EndsAt);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, (await CreateTeam("Gündüz Ekibi")).WorkingHours.Days);
    }

    [Fact]
    public async Task Me_ShowsOwnTeam_LeaderSeesMembersDetail()
    {
        var team = await CreateTeam("Asfalt Ekibi 1", "ROAD_DAMAGE");
        await AddMember(team.Id, Ali);
        await AddMember(team.Id, Veli);
        await MakeLeader(team.Id, Ali);

        var member = (await Staff(Veli).GetFromJsonAsync<MyTeamDto>("/api/Teams/me"))!;
        Assert.Equal(team.Id, member.TeamId);
        Assert.False(member.IsLeader);
        Assert.Equal("Ali Yılmaz", member.LeaderName);
        Assert.Equal(Veli, member.Me.UserId);
        Assert.Equal(Ali, Assert.Single(member.TeamMates).UserId);
        Assert.Null(member.Members);

        var leader = (await Staff(Ali).GetFromJsonAsync<MyTeamDto>("/api/Teams/me"))!;
        Assert.True(leader.IsLeader);
        Assert.Equal(2, leader.Members!.Count);

        Assert.Equal(HttpStatusCode.NotFound, (await Staff("ekipte-olmayan").GetAsync("/api/Teams/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _fen.GetAsync("/api/Teams/me")).StatusCode);
    }
}
