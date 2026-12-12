using Microsoft.AspNetCore.Mvc;

using ReportService.Filters;
using ReportService.Services;

namespace ReportService.Controllers;

// Yalnızca RoutingService çağırır; servis anahtarı ister
[ApiController]
[Route("internal/reports")]
[RequireServiceKey]
public class InternalReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    public InternalReportsController(IReportService reportService)
    {
        _reportService = reportService;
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
