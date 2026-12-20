using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using ReportService.Clients;
using ReportService.Constants;
using ReportService.DTOs;
using ReportService.Services;

namespace ReportService.Controllers;

// Manuel inceleme: kurum yöneticisi benzer ihbarları birleştirir ya da yanlış bağlananı ayırır.
// Yalnızca kurumun ilindeki ihbarlara (havuzda gördüklerine) dokunabilir
[ApiController]
[Route("api/Reports")]
[Authorize(Policy = AuthorizationPolicyNames.OrganizationManagerOnly)]
public class ReportReviewController : ControllerBase
{
    private readonly IReportReviewService _reviewService;
    private readonly IOrganizationClient _organizationClient;

    public ReportReviewController(IReportReviewService reviewService, IOrganizationClient organizationClient)
    {
        _reviewService = reviewService;
        _organizationClient = organizationClient;
    }

    [HttpPost("{reportId:guid}/merge")]
    public Task<IActionResult> Merge(Guid reportId, [FromBody] MergeReportDto dto)
    {
        return Review(reviewer => _reviewService.MergeAsync(reportId, dto.TargetReportId, reviewer));
    }

    [HttpPost("{reportId:guid}/unlink")]
    public Task<IActionResult> Unlink(Guid reportId)
    {
        return Review(reviewer => _reviewService.UnlinkAsync(reportId, reviewer));
    }

    private async Task<IActionResult> Review(Func<Reviewer, Task<ReportGroupDto>> action)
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

        var reviewer = new Reviewer(
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "",
            organization.Id,
            organization.City);

        try
        {
            return Ok(await action(reviewer));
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
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Yönlendirme servisine ulaşılamadı; işlem yapılmadı.");
        }
    }
}
