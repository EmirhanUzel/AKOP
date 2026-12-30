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
// İhbar üzerindeki işlemler ihbarın biriminde; kurum hesabı yalnızca dağıtır (yeniden yönlendirir, birime atar)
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
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public Task<IActionResult> Merge(Guid reportId, [FromBody] MergeReportDto dto)
    {
        return Review(reviewer => _reviewService.MergeAsync(reportId, dto.TargetReportId, reviewer));
    }

    [HttpPost("{reportId:guid}/unlink")]
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public Task<IActionResult> Unlink(Guid reportId)
    {
        return Review(reviewer => _reviewService.UnlinkAsync(reportId, reviewer));
    }

    // Yönlendirilemeyen ihbarı yeniden yönlendir (inceleme kuyruğundaki "Kuruma yönlendirilemedi")
    [HttpPost("{reportId:guid}/reroute")]
    [Authorize(Policy = AuthorizationPolicyNames.OrganizationManagerOnly)]
    public Task<IActionResult> Reroute(Guid reportId)
    {
        return Review(reviewer => _reviewService.RerouteAsync(reportId, reviewer));
    }

    // Yanlış kategoriyi düzelt; ihbar yeni kategoriye göre yeniden yönlendirilir
    [HttpPost("{reportId:guid}/category")]
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public Task<IActionResult> ChangeCategory(Guid reportId, [FromBody] ChangeCategoryDto dto)
    {
        return Review(reviewer => _reviewService.ChangeCategoryAsync(reportId, dto.CategoryCode, dto.SubcategoryCode, reviewer));
    }

    // Üstlenen birim işi bitirince ihbarı "Çözüldü" yapar; yalnızca "Devam eden" ihbar çözülebilir
    [HttpPost("{reportId:guid}/resolve")]
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public Task<IActionResult> Resolve(Guid reportId)
    {
        return Review(reviewer => _reviewService.ResolveAsync(reportId, reviewer));
    }

    // Karar A: hiçbir birime yönlendirilemeyen ya da yanlış birime düşen ihbarı kurum kendi birimine atar
    [HttpPost("{reportId:guid}/assign")]
    [Authorize(Policy = AuthorizationPolicyNames.OrganizationManagerOnly)]
    public Task<IActionResult> Assign(Guid reportId, [FromBody] AssignReportDto dto)
    {
        return Review(async reviewer =>
        {
            var department = (await _organizationClient.GetOwnDepartmentsAsync(Request.Headers.Authorization.ToString()))
                .FirstOrDefault(item => item.Id == dto.DepartmentId)
                ?? throw new ArgumentException("Birim bu kuruma ait değil.");

            return await _reviewService.AssignAsync(reportId, department, reviewer);
        });
    }

    private async Task<IActionResult> Review<T>(Func<Reviewer, Task<T>> action)
    {
        var (reviewer, error) = await CurrentOrganization.ResolveAsync(this, _organizationClient);

        if (reviewer == null)
        {
            return error!;
        }

        try
        {
            return Ok(await action(reviewer));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(exception.Message);
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, exception.Message);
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
