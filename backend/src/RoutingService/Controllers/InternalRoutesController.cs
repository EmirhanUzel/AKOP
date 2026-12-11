using Microsoft.AspNetCore.Mvc;

using RoutingService.DTOs;
using RoutingService.Filters;
using RoutingService.Services;

namespace RoutingService.Controllers;

// Yalnızca ReportService çağırır; vatandaşın JWT'si değil servis anahtarı ister
[ApiController]
[Route("internal/routes")]
[RequireServiceKey]
public class InternalRoutesController : ControllerBase
{
    private const int MaxReportIds = 200;

    private readonly IRouteService _routeService;

    public InternalRoutesController(IRouteService routeService)
    {
        _routeService = routeService;
    }

    [HttpPost]
    public async Task<IActionResult> Route([FromBody] CreateRouteDto dto)
    {
        try
        {
            return Ok(await _routeService.RouteAsync(dto));
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "InstitutionService'e ulaşılamadı; ihbar sonra yeniden yönlendirilebilir.");
        }
    }

    // Örnek: /internal/routes?reportIds=a&reportIds=b
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] List<Guid> reportIds)
    {
        if (reportIds.Count == 0 || reportIds.Count > MaxReportIds)
        {
            return BadRequest($"1 ile {MaxReportIds} arasında ihbar id'si gönderilmelidir.");
        }

        return Ok(await _routeService.GetSummariesAsync(reportIds));
    }
}
