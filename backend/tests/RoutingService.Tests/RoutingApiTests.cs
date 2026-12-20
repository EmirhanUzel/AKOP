using System.Net;
using System.Net.Http.Json;

using RoutingService.Clients;
using RoutingService.DTOs;

namespace RoutingService.Tests;

public class RoutingApiTests : IDisposable
{
    private static readonly Guid Cankaya = Guid.NewGuid();
    private static readonly Guid Buyuksehir = Guid.NewGuid();

    private readonly RoutingApiFactory _factory = new();

    public RoutingApiTests()
    {
        _factory.Institution.Responsible = new()
        {
            new ResponsibleOrganization(Cankaya, "Çankaya Belediyesi", Guid.NewGuid(), "Fen İşleri Müdürlüğü"),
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

    private Task<HttpResponseMessage> Accept(Guid organizationId, Guid candidateId, string role = "OrgManager")
    {
        return _factory.UserClient(role, organizationId).PostAsync($"/api/Candidates/{candidateId}/accept", null);
    }

    private Task<HttpResponseMessage> Reject(Guid organizationId, Guid candidateId, string reason)
    {
        return _factory.UserClient("OrgManager", organizationId)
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

        Assert.Equal(HttpStatusCode.NotFound, (await Accept(Buyuksehir, candidateId)).StatusCode);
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
        await Route(reportId);

        Assert.Equal("Rejected", (await Mine(Cankaya)).Single().Status);
        Assert.Equal("Proposed", (await Mine(Buyuksehir)).Single().Status);
    }

    [Fact]
    public async Task RouteAgain_AfterWithdraw_RestoresCandidates()
    {
        var reportId = Guid.NewGuid();
        await Route(reportId);
        await Withdraw(reportId);

        var summary = await Route(reportId);

        Assert.Equal("Proposed", summary.State);
        Assert.Equal(2, summary.Organizations.Count);
        Assert.Equal(1, _factory.Institution.Calls);
    }
}
