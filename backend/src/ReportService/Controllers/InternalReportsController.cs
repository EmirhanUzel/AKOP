using Microsoft.AspNetCore.Mvc;

using ReportService.DTOs;
using ReportService.Filters;
using ReportService.Services;

namespace ReportService.Controllers;

// Yalnızca RoutingService ve WorkOrderService çağırır; servis anahtarı ister
[ApiController]
[Route("internal/reports")]
[RequireServiceKey]
public class InternalReportsController : ControllerBase
{
    private readonly IReportService _reportService;
    private readonly IReportReviewService _reviewService;

    public InternalReportsController(IReportService reportService, IReportReviewService reviewService)
    {
        _reportService = reportService;
        _reviewService = reviewService;
    }

    // İş emri tamamlandı: ihbar (grubuyla) "Çözüldü" olur. Yalnızca üstlenen birimin iş emri (değilse 403)
    [HttpPost("{reportId:guid}/resolved")]
    public async Task<IActionResult> Resolved(Guid reportId, [FromBody] ResolvedByWorkOrderDto dto)
    {
        try
        {
            return Ok(await _reviewService.ResolveByWorkOrderAsync(reportId, dto.OrganizationId, dto.DepartmentId));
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
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Yönlendirme servisine ulaşılamadı.");
        }
    }

    // Kurum üstlendi: "Onay bekleyen" ihbar "Devam eden" olur
    [HttpPost("{reportId:guid}/accepted")]
    public async Task<IActionResult> Accepted(Guid reportId)
    {
        return await _reportService.MarkAcceptedAsync(reportId)
            ? NoContent()
            : NotFound();
    }
}
