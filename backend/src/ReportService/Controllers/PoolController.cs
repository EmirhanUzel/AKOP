using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using ReportService.Clients;
using ReportService.Constants;
using ReportService.Services;

namespace ReportService.Controllers;

// ReportsController vatandaşa ait; havuz kurum kullanıcılarına
[ApiController]
[Route("api/Reports/pool")]
[Authorize(Policy = AuthorizationPolicyNames.OrganizationMemberOnly)]
public class PoolController : ControllerBase
{
    private readonly IReportService _reportService;
    private readonly IOrganizationClient _organizationClient;

    public PoolController(IReportService reportService, IOrganizationClient organizationClient)
    {
        _reportService = reportService;
        _organizationClient = organizationClient;
    }

    // Kurumun ilindeki ana ihbarlar, önceliğe göre sıralı. Kurumun ili istemciden alınmaz, InstitutionService'ten okunur
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        OrganizationInfo? organization;

        try
        {
            organization = await _organizationClient.GetCurrentAsync(Request.Headers.Authorization.ToString());
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Kurum bilgisi alınamadı.");
        }

        if (organization == null)
        {
            return Forbid();
        }

        return Ok(await _reportService.GetPoolAsync(organization.City));
    }
}
