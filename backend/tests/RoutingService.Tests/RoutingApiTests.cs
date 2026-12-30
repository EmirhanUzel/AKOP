using System.Net;
using System.Net.Http.Json;

using RoutingService.Clients;
using RoutingService.DTOs;

namespace RoutingService.Tests;

public class RoutingApiTests : IDisposable
{
    private static readonly Guid Cankaya = Guid.NewGuid();
    private static readonly Guid Buyuksehir = Guid.NewGuid();
    private static readonly Guid CankayaFen = Guid.NewGuid();

    private readonly RoutingApiFactory _factory = new();

    public RoutingApiTests()
    {
        _factory.Institution.Responsible = new()
        {
            new ResponsibleOrganization(Cankaya, "Çankaya Belediyesi", CankayaFen, "Fen İşleri Müdürlüğü"),
            new ResponsibleOrganization(Buyuksehir, "Ankara Büyükşehir Belediyesi", Guid.NewGuid(), "Yol Bakım Dairesi")
        };
    }

    public void Dispose() => _factory.Dispose();

    private async Task<RouteSummaryDto> Route(Guid reportId, string? city = "Ankara", string? district = "Çankaya")
    {
        var response = await _factory.ServiceClient().PostAsJsonAsync("/internal/routes", new
        {
            reportId,
            categoryCode = "ROAD_DAMAGE",
            city,
            district
        });

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RouteSummaryDto>())!;
    }

    private async Task<List<CandidateResponseDto>> Mine(Guid organizationId)
    {
        return (await _factory.UserClient("OrgManager", organizationId)
            .GetFromJsonAsync<List<CandidateResponseDto>>("/api/Candidates/mine"))!;
    }

    private async Task<RouteSummaryDto> Summary(Guid reportId)
    {
        return (await _factory.ServiceClient()
            .GetFromJsonAsync<List<RouteSummaryDto>>($"/internal/routes?reportIds={reportId}"))!.Single();
    }

    // Üstlenme ve ret birimin işi: adayın birimindeki birim hesabıyla yapılır
    private async Task<HttpClient> DepartmentOf(Guid organizationId, Guid candidateId, string role = "DepartmentManager")
    {
        var candidate = (await Mine(organizationId)).Single(item => item.Id == candidateId);

        return _factory.UserClient(role, organizationId, candidate.DepartmentId);
    }

    private async Task<HttpResponseMessage> Accept(Guid organizationId, Guid candidateId, string role = "DepartmentManager")
    {
        return await (await DepartmentOf(organizationId, candidateId, role)).PostAsync($"/api/Candidates/{candidateId}/accept", null);
    }

    private async Task<HttpResponseMessage> Reject(Guid organizationId, Guid candidateId, string reason)
    {
        return await (await DepartmentOf(organizationId, candidateId))
            .PostAsJsonAsync($"/api/Candidates/{candidateId}/reject", new { reason });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("yanlis-anahtar")]
    public async Task InternalRoutes_WithoutValidServiceKey_Is401(string? key)
    {
        var response = await _factory.ServiceClient(key).PostAsJsonAsync("/internal/routes", new { reportId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task InternalRoutes_WithCitizenJwt_Is401()
    {
        var response = await _factory.UserClient("Citizen", null).GetAsync($"/internal/routes?reportIds={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Route_ProposesToEveryResponsibleOrganization()
    {
        var summary = await Route(Guid.NewGuid());

        Assert.Equal("Proposed", summary.State);
        Assert.Equal(new[] { "Çankaya Belediyesi", "Ankara Büyükşehir Belediyesi" }, summary.Organizations.Select(o => o.Name));
        Assert.All(summary.Organizations, organization => Assert.Equal("Proposed", organization.Status));
        Assert.Null(summary.AcceptedBy);
        Assert.Null(summary.AcceptedByOrganizationId);
    }

    [Fact]
    public async Task Route_IsIdempotent()
    {
        var reportId = Guid.NewGuid();

        await Route(reportId);
        var second = await Route(reportId);

        Assert.Equal(1, _factory.Institution.Calls);
        Assert.Equal(2, second.Organizations.Count);
        Assert.Single(await Mine(Cankaya));
    }

    [Fact]
    public async Task Route_WithoutCity_IsUnroutedAndDoesNotCallInstitution()
    {
        var summary = await Route(Guid.NewGuid(), city: null, district: null);

        Assert.Equal("Unrouted", summary.State);
        Assert.Equal(0, _factory.Institution.Calls);
    }

    [Fact]
    public async Task Route_NoResponsible_IsUnrouted_AndCanBeRetriedLater()
    {
        var reportId = Guid.NewGuid();
        var responsible = _factory.Institution.Responsible;
        _factory.Institution.Responsible = new();

        Assert.Equal("Unrouted", (await Route(reportId)).State);

        _factory.Institution.Responsible = responsible;

        Assert.Equal("Proposed", (await Route(reportId)).State);
    }

    [Fact]
    public async Task Route_InstitutionDown_Is503()
    {
        _factory.Institution.Fail = true;

        var response = await _factory.ServiceClient().PostAsJsonAsync("/internal/routes", new
        {
            reportId = Guid.NewGuid(), categoryCode = "ROAD_DAMAGE", city = "Ankara"
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Summaries_UnknownReportIsUnrouted_AndIdsAreRequired()
    {
        Assert.Equal("Unrouted", (await Summary(Guid.NewGuid())).State);
        Assert.Equal(HttpStatusCode.BadRequest, (await _factory.ServiceClient().GetAsync("/internal/routes")).StatusCode);
    }

    [Fact]
    public async Task Mine_ShowsOnlyOwnCandidates()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);

        var cankaya = await Mine(Cankaya);
        var other = await Mine(Guid.NewGuid());

        Assert.Equal("Fen İşleri Müdürlüğü", Assert.Single(cankaya).DepartmentName);
        Assert.Equal(CankayaFen, cankaya[0].DepartmentId);
        Assert.Equal(reportId, cankaya[0].ReportId);
        Assert.Empty(other);
    }

    [Fact]
    public async Task Mine_CitizenIsForbidden()
    {
        var response = await _factory.UserClient("Citizen", null).GetAsync("/api/Candidates/mine");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Accept_ClosesOtherCandidates_AndNotifiesReportService()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        var candidate = (await Mine(Cankaya)).Single();

        var response = await Accept(Cankaya, candidate.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new[] { reportId }, _factory.Reports.Accepted);

        var summary = await Summary(reportId);
        Assert.Equal("Accepted", summary.State);
        Assert.Equal("Çankaya Belediyesi", summary.AcceptedBy);
        Assert.Equal(Cankaya, summary.AcceptedByOrganizationId);

        var buyuksehir = (await Mine(Buyuksehir)).Single();
        Assert.Equal("Closed", buyuksehir.Status);
        Assert.Equal("Çankaya Belediyesi", buyuksehir.AcceptedByOrganizationName);
    }

    [Fact]
    public async Task Accept_AfterAnotherOrganization_Is409()
    {
        await Route(Guid.NewGuid());
        await Accept(Cankaya, (await Mine(Cankaya)).Single().Id);

        var response = await Accept(Buyuksehir, (await Mine(Buyuksehir)).Single().Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("başka bir kurum üstlendi", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Accept_Twice_Is409()
    {
        await Route(Guid.NewGuid());
        var candidateId = (await Mine(Cankaya)).Single().Id;
        await Accept(Cankaya, candidateId);

        Assert.Equal(HttpStatusCode.Conflict, (await Accept(Cankaya, candidateId)).StatusCode);
    }

    [Fact]
    public async Task Accept_OtherOrganizationsCandidate_Is404()
    {
        await Route(Guid.NewGuid());
        var candidateId = (await Mine(Cankaya)).Single().Id;

        var buyuksehir = _factory.UserClient("DepartmentManager", Buyuksehir, CankayaFen);

        Assert.Equal(HttpStatusCode.NotFound, (await buyuksehir.PostAsync($"/api/Candidates/{candidateId}/accept", null)).StatusCode);
    }

    [Fact]
    public async Task Accept_OrgManagerIsForbidden_DecisionBelongsToDepartment()
    {
        await Route(Guid.NewGuid());
        var candidateId = (await Mine(Cankaya)).Single().Id;
        var manager = _factory.UserClient("OrgManager", Cankaya);

        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsync($"/api/Candidates/{candidateId}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await manager.PostAsJsonAsync($"/api/Candidates/{candidateId}/reject", new { reason = "Bizim işimiz değil, başka birim." })).StatusCode);
    }

    [Fact]
    public async Task Department_SeesAndDecidesOnlyOwnCandidates()
    {
        await Route(Guid.NewGuid());
        var candidateId = (await Mine(Cankaya)).Single().Id;
        var fen = _factory.UserClient("DepartmentManager", Cankaya, CankayaFen);
        var temizlik = _factory.UserClient("DepartmentManager", Cankaya, Guid.NewGuid());

        Assert.Single((await fen.GetFromJsonAsync<List<CandidateResponseDto>>("/api/Candidates/mine"))!);
        Assert.Empty((await temizlik.GetFromJsonAsync<List<CandidateResponseDto>>("/api/Candidates/mine"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await temizlik.PostAsync($"/api/Candidates/{candidateId}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await fen.PostAsync($"/api/Candidates/{candidateId}/accept", null)).StatusCode);
    }

    [Fact]
    public async Task DepartmentManager_WithoutDepartmentClaim_IsForbidden()
    {
        await Route(Guid.NewGuid());
        var candidateId = (await Mine(Cankaya)).Single().Id;

        var response = await _factory.UserClient("DepartmentManager", Cankaya).PostAsync($"/api/Candidates/{candidateId}/accept", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<HttpResponseMessage> Assign(Guid reportId, Guid organizationId, Guid departmentId, string departmentName)
    {
        return await _factory.ServiceClient().PostAsJsonAsync($"/internal/routes/{reportId}/assign", new
        {
            organizationId,
            organizationName = "Çankaya Belediyesi",
            departmentId,
            departmentName,
            byUserId = "manager-1"
        });
    }

    [Fact]
    public async Task Assign_UnroutedReport_CreatesCandidateForDepartment()
    {
        var reportId = Guid.NewGuid();
        _factory.Institution.Responsible = new();
        await Route(reportId);
        Assert.Equal("Unrouted", (await Summary(reportId)).State);

        var response = await Assign(reportId, Cankaya, CankayaFen, "Fen İşleri Müdürlüğü");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var summary = await Summary(reportId);
        Assert.Equal("Proposed", summary.State);
        var organization = Assert.Single(summary.Organizations);
        Assert.Equal(CankayaFen, organization.DepartmentId);
        Assert.Equal(Cankaya, organization.OrganizationId);
    }

    [Fact]
    public async Task Assign_RejectedCandidate_ReopensInNewDepartment()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        var candidate = (await Mine(Cankaya)).Single();
        await Reject(Cankaya, candidate.Id, "Bu iş Fen İşleri'nin değil, park işi.");
        var park = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.OK, (await Assign(reportId, Cankaya, park, "Park ve Bahçeler Müdürlüğü")).StatusCode);

        var reopened = (await Mine(Cankaya)).Single();
        Assert.Equal("Proposed", reopened.Status);
        Assert.Equal(park, reopened.DepartmentId);
        Assert.Equal(HttpStatusCode.BadRequest, (await Assign(reportId, Cankaya, park, "Park ve Bahçeler Müdürlüğü")).StatusCode);
    }

    [Fact]
    public async Task Assign_AfterAnotherOrganizationAccepted_Is409()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        await Accept(Buyuksehir, (await Mine(Buyuksehir)).Single().Id);

        Assert.Equal(HttpStatusCode.Conflict, (await Assign(reportId, Cankaya, CankayaFen, "Fen İşleri Müdürlüğü")).StatusCode);
    }

    [Fact]
    public async Task Summary_CarriesAcceptingDepartment()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        await Accept(Cankaya, (await Mine(Cankaya)).Single().Id);

        var summary = await Summary(reportId);

        Assert.Equal(CankayaFen, summary.AcceptedByDepartmentId);
    }

    [Fact]
    public async Task Accept_FieldStaffIsForbidden()
    {
        await Route(Guid.NewGuid());
        var candidateId = (await Mine(Cankaya)).Single().Id;

        Assert.Equal(HttpStatusCode.Forbidden, (await Accept(Cankaya, candidateId, "FieldStaff")).StatusCode);
    }

    [Fact]
    public async Task Accept_StillSucceedsWhenReportServiceIsDown()
    {
        _factory.Reports.Fail = true;
        var reportId = Guid.NewGuid();
        await Route(reportId);

        var response = await Accept(Cankaya, (await Mine(Cankaya)).Single().Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Accepted", (await Summary(reportId)).State);
    }

    [Theory]
    [InlineData("")]
    [InlineData("kısa")]
    [InlineData("   dokuz    ")]
    public async Task Reject_ReasonShorterThanTen_Is400(string reason)
    {
        await Route(Guid.NewGuid());

        var response = await Reject(Cankaya, (await Mine(Cankaya)).Single().Id, reason);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Reject_ThenRejectOrAcceptAgain_Is409()
    {
        await Route(Guid.NewGuid());
        var candidateId = (await Mine(Cankaya)).Single().Id;

        var response = await Reject(Cankaya, candidateId, "Bu bölge bizim sorumluluğumuzda değil.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Rejected", (await response.Content.ReadFromJsonAsync<CandidateResponseDto>())!.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await Reject(Cankaya, candidateId, "Bu bölge bizim sorumluluğumuzda değil.")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Accept(Cankaya, candidateId)).StatusCode);
    }

    [Fact]
    public async Task AllRejected_IsRejected_OneLeft_IsProposed()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);

        await Reject(Cankaya, (await Mine(Cankaya)).Single().Id, "Bu bölge bizim sorumluluğumuzda değil.");
        Assert.Equal("Proposed", (await Summary(reportId)).State);

        await Reject(Buyuksehir, (await Mine(Buyuksehir)).Single().Id, "İlçe belediyesinin işi, bize ait değil.");
        var summary = await Summary(reportId);

        Assert.Equal("Rejected", summary.State);
        Assert.All(summary.Organizations, organization => Assert.Equal("Rejected", organization.Status));
    }

    private Task<HttpResponseMessage> Withdraw(Guid reportId)
    {
        return _factory.ServiceClient().PostAsync($"/internal/routes/{reportId}/withdraw", null);
    }

    [Fact]
    public async Task Withdraw_RequiresServiceKey()
    {
        var response = await _factory.ServiceClient(null).PostAsync($"/internal/routes/{Guid.NewGuid()}/withdraw", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Withdraw_HidesCandidates_AndReportIsUnrouted()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);

        var response = await Withdraw(reportId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var summary = await Summary(reportId);
        Assert.Equal("Unrouted", summary.State);
        Assert.Empty(summary.Organizations);
        Assert.Equal("Withdrawn", (await Mine(Cankaya)).Single().Status);
    }

    [Fact]
    public async Task Withdrawn_CannotBeAccepted()
    {
        await Route(Guid.NewGuid());
        var candidateId = (await Mine(Cankaya)).Single().Id;
        await Withdraw((await Mine(Cankaya)).Single().ReportId);

        var response = await Accept(Cankaya, candidateId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("birleştirildi", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Withdraw_AfterAccept_Is409()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        await Accept(Cankaya, (await Mine(Cankaya)).Single().Id);

        var response = await Withdraw(reportId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Accepted", (await Summary(reportId)).State);
    }

    [Fact]
    public async Task Withdraw_KeepsRejections()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        await Reject(Cankaya, (await Mine(Cankaya)).Single().Id, "Bu bölge bizim sorumluluğumuzda değil.");

        await Withdraw(reportId);

        Assert.Equal("Rejected", (await Mine(Cankaya)).Single().Status);
        Assert.Equal("Withdrawn", (await Mine(Buyuksehir)).Single().Status);

        // Ayrılınca yalnızca geri çekilen aday açılır
        await Reroute(reportId, "ROAD_DAMAGE", reopenRejected: false);

        Assert.Equal("Rejected", (await Mine(Cankaya)).Single().Status);
        Assert.Equal("Proposed", (await Mine(Buyuksehir)).Single().Status);
    }

    private async Task<HttpResponseMessage> RerouteRaw(Guid reportId, string category, bool reopenRejected = true)
    {
        return await _factory.ServiceClient().PostAsJsonAsync($"/internal/routes/{reportId}/reroute", new
        {
            categoryCode = category,
            city = "Ankara",
            district = "Çankaya",
            reopenRejected,
            byUserId = "user-1"
        });
    }

    private async Task<RouteSummaryDto> Reroute(Guid reportId, string category, bool reopenRejected = true)
    {
        var response = await RerouteRaw(reportId, category, reopenRejected);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RouteSummaryDto>())!;
    }

    private static readonly Guid CankayaTemizlik = Guid.NewGuid();

    // Çöp: Çankaya'nın Temizlik birimi sorumlu, Büyükşehir değil
    private void WasteIsCankayaOnly()
    {
        _factory.Institution.Responsible = new()
        {
            new ResponsibleOrganization(Cankaya, "Çankaya Belediyesi", CankayaTemizlik, "Temizlik İşleri Müdürlüğü")
        };
    }

    [Fact]
    public async Task Reroute_AfterWithdraw_RestoresCandidates()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        await Withdraw(reportId);

        var summary = await Reroute(reportId, "ROAD_DAMAGE", reopenRejected: false);

        Assert.Equal("Proposed", summary.State);
        Assert.Equal(2, summary.Organizations.Count);
    }

    [Fact]
    public async Task Reroute_NeverRoutedReport_ProposesResponsible()
    {
        var summary = await Reroute(Guid.NewGuid(), "ROAD_DAMAGE", reopenRejected: false);

        Assert.Equal("Proposed", summary.State);
        Assert.Equal(2, summary.Organizations.Count);
    }

    [Fact]
    public async Task Reroute_NewCategory_ChangesDepartment_AndWithdrawsOthers()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        WasteIsCankayaOnly();

        var summary = await Reroute(reportId, "WASTE");

        var organization = Assert.Single(summary.Organizations);
        Assert.Equal("Temizlik İşleri Müdürlüğü", organization.DepartmentName);
        Assert.Equal("Proposed", summary.State);
        Assert.Equal("Withdrawn", (await Mine(Buyuksehir)).Single().Status);
        Assert.Equal("Temizlik İşleri Müdürlüğü", (await Mine(Cankaya)).Single().DepartmentName);
    }

    [Fact]
    public async Task Reroute_NewCategory_ReopensRejectionOfStillResponsible()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        await Reject(Cankaya, (await Mine(Cankaya)).Single().Id, "Yol bize ait değil, çöp ise bakarız.");
        WasteIsCankayaOnly();

        await Reroute(reportId, "WASTE");

        Assert.Equal("Proposed", (await Mine(Cankaya)).Single().Status);
    }

    [Fact]
    public async Task Reroute_AddsNewOrganization()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        var aski = Guid.NewGuid();
        _factory.Institution.Responsible = new()
        {
            new ResponsibleOrganization(aski, "ASKİ", Guid.NewGuid(), "Şebeke Dairesi")
        };

        var summary = await Reroute(reportId, "WATER_LEAK");

        Assert.Equal("ASKİ", Assert.Single(summary.Organizations).Name);
        Assert.Equal("Proposed", (await Mine(aski)).Single().Status);
    }

    [Fact]
    public async Task Reroute_NoResponsible_IsUnrouted()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        _factory.Institution.Responsible = new();

        var summary = await Reroute(reportId, "OTHER");

        Assert.Equal("Unrouted", summary.State);
        Assert.Empty(summary.Organizations);
    }

    [Fact]
    public async Task Reroute_AfterAccept_Is409_NothingChanges()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        await Accept(Cankaya, (await Mine(Cankaya)).Single().Id);
        WasteIsCankayaOnly();

        var response = await RerouteRaw(reportId, "WASTE");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Fen İşleri Müdürlüğü", (await Mine(Cankaya)).Single().DepartmentName);
    }

    [Fact]
    public async Task Reroute_InstitutionDown_Is503()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        _factory.Institution.Fail = true;

        var response = await RerouteRaw(reportId, "WASTE");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    private Task<HttpResponseMessage> ChangeDepartment(Guid organizationId, Guid candidateId, Guid departmentId, string role = "OrgManager")
    {
        return _factory.UserClient(role, organizationId)
            .PostAsJsonAsync($"/api/Candidates/{candidateId}/department", new { departmentId });
    }

    [Fact]
    public async Task ChangeDepartment_MovesToOwnDepartment()
    {
        await Route(Guid.NewGuid());
        var candidate = (await Mine(Cankaya)).Single();
        _factory.Institution.Departments = new() { new DepartmentInfo(CankayaTemizlik, "Temizlik İşleri Müdürlüğü") };

        var response = await ChangeDepartment(Cankaya, candidate.Id, CankayaTemizlik);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Temizlik İşleri Müdürlüğü", (await Mine(Cankaya)).Single().DepartmentName);
        Assert.Equal(CankayaTemizlik, (await Mine(Cankaya)).Single().DepartmentId);
        Assert.Equal("Proposed", (await Mine(Cankaya)).Single().Status);
    }

    [Fact]
    public async Task ChangeDepartment_AfterAccept_IsAllowed()
    {
        await Route(Guid.NewGuid());
        var candidate = (await Mine(Cankaya)).Single();
        await Accept(Cankaya, candidate.Id);
        _factory.Institution.Departments = new() { new DepartmentInfo(CankayaTemizlik, "Temizlik İşleri Müdürlüğü") };

        var response = await ChangeDepartment(Cankaya, candidate.Id, CankayaTemizlik);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Accepted", (await Mine(Cankaya)).Single().Status);
    }

    [Fact]
    public async Task ChangeDepartment_UnknownDepartment_Is400()
    {
        await Route(Guid.NewGuid());
        var candidate = (await Mine(Cankaya)).Single();
        _factory.Institution.Departments = new();

        var response = await ChangeDepartment(Cankaya, candidate.Id, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ChangeDepartment_OtherOrganizationsCandidate_Is404()
    {
        await Route(Guid.NewGuid());
        var candidate = (await Mine(Cankaya)).Single();

        var response = await ChangeDepartment(Buyuksehir, candidate.Id, CankayaTemizlik);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ChangeDepartment_ClosedCandidate_Is409()
    {
        await Route(Guid.NewGuid());
        await Accept(Cankaya, (await Mine(Cankaya)).Single().Id);
        var closed = (await Mine(Buyuksehir)).Single();

        var response = await ChangeDepartment(Buyuksehir, closed.Id, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ChangeDepartment_AfterReject_ReopensForNewDepartment()
    {
        await Route(Guid.NewGuid());
        var candidate = (await Mine(Cankaya)).Single();
        await Reject(Cankaya, candidate.Id, "Bu iş Fen İşleri'nin değil, temizlik işi.");
        _factory.Institution.Departments = new() { new DepartmentInfo(CankayaTemizlik, "Temizlik İşleri Müdürlüğü") };

        var response = await ChangeDepartment(Cankaya, candidate.Id, CankayaTemizlik);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var reopened = (await Mine(Cankaya)).Single();
        Assert.Equal("Proposed", reopened.Status);
        Assert.Equal("Temizlik İşleri Müdürlüğü", reopened.DepartmentName);
        Assert.Equal(HttpStatusCode.OK, (await Accept(Cankaya, candidate.Id)).StatusCode);
    }

    [Fact]
    public async Task ChangeDepartment_AfterReject_OtherOrganizationAccepted_Is409()
    {
        await Route(Guid.NewGuid());
        var candidate = (await Mine(Cankaya)).Single();
        await Reject(Cankaya, candidate.Id, "Bu iş Fen İşleri'nin değil, temizlik işi.");
        await Accept(Buyuksehir, (await Mine(Buyuksehir)).Single().Id);
        _factory.Institution.Departments = new() { new DepartmentInfo(CankayaTemizlik, "Temizlik İşleri Müdürlüğü") };

        var response = await ChangeDepartment(Cankaya, candidate.Id, CankayaTemizlik);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Rejected", (await Mine(Cankaya)).Single().Status);
    }

    [Fact]
    public async Task ChangeDepartment_FieldStaff_Is403()
    {
        await Route(Guid.NewGuid());
        var candidate = (await Mine(Cankaya)).Single();

        var response = await ChangeDepartment(Cankaya, candidate.Id, CankayaTemizlik, "FieldStaff");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
