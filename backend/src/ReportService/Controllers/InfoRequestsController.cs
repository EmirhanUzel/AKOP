using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using ReportService.Clients;
using ReportService.Constants;
using ReportService.DTOs;
using ReportService.Services;

namespace ReportService.Controllers;

// Kurum tarafı: ek bilgi iste, talepleri ve yanıtları gör. Vatandaşın yanıt ucu ReportsController'da
[ApiController]
[Route("api/Reports/{reportId:guid}/info-requests")]
[Authorize(Policy = AuthorizationPolicyNames.OrganizationMemberOnly)]
public class InfoRequestsController : ControllerBase
{
    private readonly IInfoRequestService _infoRequestService;
    private readonly IOrganizationClient _organizationClient;

    public InfoRequestsController(IInfoRequestService infoRequestService, IOrganizationClient organizationClient)
    {
        _infoRequestService = infoRequestService;
        _organizationClient = organizationClient;
    }

    [HttpPost]
    public async Task<IActionResult> Create(Guid reportId, [FromBody] CreateInfoRequestDto dto)
    {
        var (reviewer, error) = await CurrentOrganization.ResolveAsync(this, _organizationClient);

        if (reviewer == null)
        {
            return error!;
        }

        try
        {
            var result = await _infoRequestService.RequestAsync(reportId, dto.Question, reviewer);
            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(exception.Message);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(exception.Message);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Get(Guid reportId)
    {
        var (reviewer, error) = await CurrentOrganization.ResolveAsync(this, _organizationClient);

        if (reviewer == null)
        {
            return error!;
        }

        try
        {
            return Ok(await _infoRequestService.GetForOrganizationAsync(reportId, reviewer));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(exception.Message);
        }
    }
}
