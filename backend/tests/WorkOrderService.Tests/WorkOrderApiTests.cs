using System.Net;
using System.Net.Http.Json;

using WorkOrderService.DTOs;

namespace WorkOrderService.Tests;

public class WorkOrderApiTests : IDisposable
{
    private static readonly Guid Cankaya = Guid.NewGuid();
    private static readonly Guid Fen = Guid.NewGuid();
    private static readonly Guid Temizlik = Guid.NewGuid();
    private static readonly Guid Buyuksehir = Guid.NewGuid();
    private const string Ali = "staff-ali";
    private const string Veli = "staff-veli";

    private readonly WorkOrderApiFactory _factory = new();
    private readonly HttpClient _fen;

    public WorkOrderApiTests()
    {
        _fen = _factory.UserClient("DepartmentManager", Cankaya, Fen);
        _factory.Routing.Default = new(Cankaya, Fen);
    }

    public void Dispose() => _factory.Dispose();

    private HttpClient Staff(string userId) => _factory.UserClient("FieldStaff", Cankaya, userId: userId);

    private async Task<WorkOrderResponseDto> Create(Guid? reportId = null)
    {
        var response = await _fen.PostAsJsonAsync("/api/WorkOrders", new
        {
            reportId = reportId ?? Guid.NewGuid(),
            title = "  Kızılay çukurunun asfaltlanması  ",
            description = "Atatürk Bulvarı, otobüs durağı önü"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<WorkOrderResponseDto>())!;
    }

    private static async Task<HttpResponseMessage> Status(HttpClient client, Guid id, string status, string? note = null)
        => await client.PostAsJsonAsync($"/api/WorkOrders/{id}/status", new { status, note });

    private Task<HttpResponseMessage> Assign(Guid id, string userId, string name = "Ali Yılmaz")
        => _fen.PostAsJsonAsync($"/api/WorkOrders/{id}/assign", new { userId, name });

    private async Task<WorkOrderResponseDto> Get(HttpClient client, Guid id)
        => (await client.GetFromJsonAsync<WorkOrderResponseDto>($"/api/WorkOrders/{id}"))!;

    [Fact]
    public async Task FullFlow_RecordsEveryStepInHistory()
    {
        var workOrder = await Create();
        Assert.Equal("Created", workOrder.Status);
        Assert.Equal("Kızılay çukurunun asfaltlanması", workOrder.Title);
        Assert.Equal(new[] { "Assigned", "Cancelled" }, workOrder.NextStatuses);

        Assert.Equal(HttpStatusCode.OK, (await Assign(workOrder.Id, Ali)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Status(Staff(Ali), workOrder.Id, "InProgress")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Status(Staff(Ali), workOrder.Id, "OnHold", "Asfalt malzemesi bekleniyor")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Status(Staff(Ali), workOrder.Id, "InProgress")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _fen.PostAsJsonAsync($"/api/WorkOrders/{workOrder.Id}/comments", new { note = "Trafik ekibine haber verildi" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Status(Staff(Ali), workOrder.Id, "Completed")).StatusCode);

        var detail = await Get(_fen, workOrder.Id);

        Assert.Equal("Completed", detail.Status);
        Assert.NotNull(detail.ClosedAt);
        Assert.Empty(detail.NextStatuses);
        Assert.Equal(
            new[] { "Created", "Assigned", "StatusChanged", "StatusChanged", "StatusChanged", "StatusChanged", "Comment", "StatusChanged" },
            detail.Events.Select(e => e.Type));
        Assert.Contains(detail.Events, e => e.ToStatus == "OnHold" && e.Note == "Asfalt malzemesi bekleniyor");
    }

    [Fact]
    public async Task InvalidTransition_Is409()
    {
        var workOrder = await Create();

        var response = await Status(_fen, workOrder.Id, "Completed");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Created", (await Get(_fen, workOrder.Id)).Status);
    }

    [Theory]
    [InlineData("OnHold")]
    [InlineData("Cancelled")]
    public async Task HoldAndCancel_NeedANote(string status)
    {
        var workOrder = await Create();
        await Assign(workOrder.Id, Ali);
        await Status(Staff(Ali), workOrder.Id, "InProgress");

        Assert.Equal(HttpStatusCode.BadRequest, (await Status(_fen, workOrder.Id, status, "  ")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Status(_fen, workOrder.Id, status, "Gerekçe")).StatusCode);
    }

    [Fact]
    public async Task UnknownStatus_Is400()
    {
        var workOrder = await Create();

        Assert.Equal(HttpStatusCode.BadRequest, (await Status(_fen, workOrder.Id, "Done")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Status(_fen, workOrder.Id, "3")).StatusCode);
    }

    [Fact]
    public async Task SecondOpenWorkOrderForSameReport_Is409_UntilClosed()
    {
        var reportId = Guid.NewGuid();
        var first = await Create(reportId);

        var duplicate = await _fen.PostAsJsonAsync("/api/WorkOrders", new { reportId, title = "İkinci" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        await Status(_fen, first.Id, "Cancelled", "Yanlış ihbara açıldı");
        await Create(reportId);
    }

    [Fact]
    public async Task Reassign_ChangesPerson_BackToCreated_ClearsIt()
    {
        var workOrder = await Create();
        await Assign(workOrder.Id, Ali);

        Assert.Equal(HttpStatusCode.OK, (await Assign(workOrder.Id, Veli, "Veli Demir")).StatusCode);
        var reassigned = await Get(_fen, workOrder.Id);
        Assert.Equal("Assigned", reassigned.Status);
        Assert.Equal("Veli Demir", reassigned.AssignedToName);
        Assert.Contains(reassigned.Events, e => e.Type == "Assigned" && e.Note == "Ali Yılmaz → Veli Demir");

        Assert.Equal(HttpStatusCode.OK, (await Status(_fen, workOrder.Id, "Created")).StatusCode);
        var back = await Get(_fen, workOrder.Id);
        Assert.Null(back.AssignedToUserId);
        Assert.Equal(HttpStatusCode.Conflict, (await Status(_fen, workOrder.Id, "Assigned")).StatusCode);
    }

    [Fact]
    public async Task FieldStaff_SeesOnlyOwn_AndCannotCancelOrAssign()
    {
        var mine = await Create();
        var other = await Create();
        await Assign(mine.Id, Ali);
        await Assign(other.Id, Veli);

        var list = await Staff(Ali).GetFromJsonAsync<List<WorkOrderResponseDto>>("/api/WorkOrders");
        Assert.Equal(mine.Id, Assert.Single(list!).Id);

        Assert.Equal(HttpStatusCode.NotFound, (await Status(Staff(Ali), other.Id, "InProgress")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Status(Staff(Ali), mine.Id, "Cancelled", "Gitmiyorum")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await Staff(Ali).PostAsJsonAsync($"/api/WorkOrders/{mine.Id}/assign", new { userId = Veli, name = "Veli" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await Staff(Ali).PostAsJsonAsync("/api/WorkOrders", new { reportId = Guid.NewGuid(), title = "x" })).StatusCode);
    }

    [Fact]
    public async Task OtherDepartmentAndOrganization_CannotSee()
    {
        var workOrder = await Create();
        var temizlik = _factory.UserClient("DepartmentManager", Cankaya, Temizlik);
        var buyuksehir = _factory.UserClient("DepartmentManager", Buyuksehir, Fen);

        Assert.Equal(HttpStatusCode.NotFound, (await temizlik.GetAsync($"/api/WorkOrders/{workOrder.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await buyuksehir.GetAsync($"/api/WorkOrders/{workOrder.Id}")).StatusCode);
        Assert.Empty((await temizlik.GetFromJsonAsync<List<WorkOrderResponseDto>>("/api/WorkOrders"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await Status(temizlik, workOrder.Id, "Cancelled", "x")).StatusCode);
    }

    [Fact]
    public async Task OrgManager_ReadsWholeOrganization_ButCannotChange()
    {
        var workOrder = await Create();
        var manager = _factory.UserClient("OrgManager", Cankaya);

        var list = await manager.GetFromJsonAsync<List<WorkOrderResponseDto>>("/api/WorkOrders");
        Assert.Single(list!);
        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync($"/api/WorkOrders/{workOrder.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Status(manager, workOrder.Id, "Cancelled", "x")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await manager.PostAsJsonAsync("/api/WorkOrders", new { reportId = Guid.NewGuid(), title = "x" })).StatusCode);
    }

    [Fact]
    public async Task Citizen_And_Anonymous_AreRejected()
    {
        var citizen = _factory.UserClient("Citizen", Cankaya);

        Assert.Equal(HttpStatusCode.Forbidden, (await citizen.GetAsync("/api/WorkOrders")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/WorkOrders")).StatusCode);
    }

    [Fact]
    public async Task List_FiltersByStatusAndReport_AndFlagsOverdue()
    {
        var reportId = Guid.NewGuid();
        var late = await _fen.PostAsJsonAsync("/api/WorkOrders", new { reportId, title = "Gecikmiş", dueAt = DateTime.UtcNow.AddDays(-1) });
        Assert.Equal(HttpStatusCode.Created, late.StatusCode);
        var other = await Create();
        await Assign(other.Id, Ali);

        var created = await _fen.GetFromJsonAsync<List<WorkOrderResponseDto>>("/api/WorkOrders?status=Created");
        var byReport = await _fen.GetFromJsonAsync<List<WorkOrderResponseDto>>($"/api/WorkOrders?reportId={reportId}");

        Assert.True(Assert.Single(created!).IsOverdue);
        Assert.Equal(reportId, Assert.Single(byReport!).ReportId);
        Assert.Equal(HttpStatusCode.BadRequest, (await _fen.GetAsync("/api/WorkOrders?status=Bitti")).StatusCode);
    }

    [Fact]
    public async Task Create_Validates()
    {
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _fen.PostAsJsonAsync("/api/WorkOrders", new { reportId = Guid.NewGuid(), title = "   " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _fen.PostAsJsonAsync("/api/WorkOrders", new { reportId = Guid.Empty, title = "Başlık" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _fen.PostAsJsonAsync("/api/WorkOrders", new { reportId = Guid.NewGuid(), title = new string('a', 201) })).StatusCode);
    }

    private Task<HttpResponseMessage> TryCreate(Guid reportId)
        => _fen.PostAsJsonAsync("/api/WorkOrders", new { reportId, title = "Çukur asfaltlanacak" });

    private async Task<Guid> InProgress()
    {
        var workOrder = await Create();
        await Assign(workOrder.Id, Ali);
        await Status(Staff(Ali), workOrder.Id, "InProgress");
        return workOrder.Id;
    }

    [Fact]
    public async Task Create_ReportNotAcceptedByThisDepartment_Is409()
    {
        var notAccepted = Guid.NewGuid();
        var otherDepartment = Guid.NewGuid();
        var otherOrganization = Guid.NewGuid();
        _factory.Routing.ByReport[notAccepted] = new(null, null);
        _factory.Routing.ByReport[otherDepartment] = new(Cankaya, Temizlik);
        _factory.Routing.ByReport[otherOrganization] = new(Buyuksehir, Fen);

        Assert.Equal(HttpStatusCode.Conflict, (await TryCreate(notAccepted)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await TryCreate(otherDepartment)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await TryCreate(otherOrganization)).StatusCode);
    }

    [Fact]
    public async Task Create_RoutingDown_Is503()
    {
        _factory.Routing.Fails = true;

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await TryCreate(Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task Complete_ResolvesReport()
    {
        var workOrder = await Create();
        await Assign(workOrder.Id, Ali);
        await Status(Staff(Ali), workOrder.Id, "InProgress");

        Assert.Equal(HttpStatusCode.OK, (await Status(Staff(Ali), workOrder.Id, "Completed")).StatusCode);

        Assert.Equal((workOrder.ReportId, Fen), Assert.Single(_factory.Report.Resolved));
    }

    [Fact]
    public async Task Complete_WhenReportRefuses_StaysOpenWithReason()
    {
        var id = await InProgress();
        _factory.Report.Refusal = "İhbarı yalnızca üstlenen birim çözebilir.";

        var response = await Status(Staff(Ali), id, "Completed");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("üstlenen birim", await response.Content.ReadAsStringAsync());
        Assert.Equal("InProgress", (await Get(_fen, id)).Status);
    }

    [Fact]
    public async Task Complete_ReportServiceDown_Is503AndStaysOpen()
    {
        var id = await InProgress();
        _factory.Report.Fails = true;

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Status(Staff(Ali), id, "Completed")).StatusCode);
        Assert.Equal("InProgress", (await Get(_fen, id)).Status);
    }

    [Fact]
    public async Task Cancel_DoesNotResolveReport()
    {
        var workOrder = await Create();

        await Status(_fen, workOrder.Id, "Cancelled", "İhbar başka birime aktarıldı.");

        Assert.Empty(_factory.Report.Resolved);
    }

    [Fact]
    public async Task Assign_NotInstitutionsFieldStaff_Is400_AndNameComesFromIdentity()
    {
        var workOrder = await Create();

        Assert.Equal(HttpStatusCode.BadRequest, (await Assign(workOrder.Id, "baska-kurumdan")).StatusCode);

        await Assign(workOrder.Id, Veli, "İstemcinin yazdığı ad");
        Assert.Equal("Veli Demir", (await Get(_fen, workOrder.Id)).AssignedToName);
    }

    private async Task<bool> IsAssigned(Guid reportId, Guid organizationId, string userId)
    {
        var result = await _factory.ServiceClient()
            .GetFromJsonAsync<Dictionary<string, bool>>(
                $"/internal/work-orders/assigned?reportId={reportId}&organizationId={organizationId}&userId={userId}");

        return result!["assigned"];
    }

    [Fact]
    public async Task InternalAssigned_TrueOnlyForAssigneeInSameOrganization()
    {
        var workOrder = await Create();
        await Assign(workOrder.Id, Ali);

        Assert.True(await IsAssigned(workOrder.ReportId, Cankaya, Ali));
        Assert.False(await IsAssigned(workOrder.ReportId, Cankaya, Veli));
        Assert.False(await IsAssigned(workOrder.ReportId, Buyuksehir, Ali));
        Assert.False(await IsAssigned(Guid.NewGuid(), Cankaya, Ali));
    }

    [Fact]
    public async Task InternalAssigned_StaysTrueAfterCompletion()
    {
        var workOrder = await Create();
        await Assign(workOrder.Id, Ali);
        await Status(Staff(Ali), workOrder.Id, "InProgress");
        await Status(Staff(Ali), workOrder.Id, "Completed");

        Assert.True(await IsAssigned(workOrder.ReportId, Cankaya, Ali));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("yanlis-anahtar")]
    public async Task InternalAssigned_WithoutValidServiceKey_Is401(string? key)
    {
        var response = await _factory.ServiceClient(key)
            .GetAsync($"/internal/work-orders/assigned?reportId={Guid.NewGuid()}&organizationId={Cankaya}&userId={Ali}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task InternalAssigned_FieldStaffTokenCannotCallIt()
    {
        var response = await Staff(Ali)
            .GetAsync($"/internal/work-orders/assigned?reportId={Guid.NewGuid()}&organizationId={Cankaya}&userId={Ali}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
