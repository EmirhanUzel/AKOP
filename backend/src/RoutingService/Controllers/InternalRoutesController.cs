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

    // ReportService, ihbar elle başka bir ihbarla birleştirilince çağırır
    [HttpPost("{reportId:guid}/withdraw")]
    public async Task<IActionResult> Withdraw(Guid reportId)
    {
        try
        {
            return Ok(await _routeService.WithdrawAsync(reportId));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(exception.Message);
        }
    }

    // Kategori düzeltildi ya da ihbar gruptan ayrıldı; güncel kategori ve konumla sorumlular yeniden bulunur
    [HttpPost("{reportId:guid}/reroute")]
    public async Task<IActionResult> Reroute(Guid reportId, [FromBody] RerouteDto dto)
    {
        try
        {
            return Ok(await _routeService.RerouteAsync(reportId, dto));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(exception.Message);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Kurum servisine ulaşılamadı.");
        }
    }

    // ReportService, kurum ihbarı bir birimine atayınca çağırır (karar A)
    [HttpPost("{reportId:guid}/assign")]
    public async Task<IActionResult> Assign(Guid reportId, [FromBody] AssignRouteDto dto)
    {
        try
        {
            return Ok(await _routeService.AssignAsync(reportId, dto));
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
