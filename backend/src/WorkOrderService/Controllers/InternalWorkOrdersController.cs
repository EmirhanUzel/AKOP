using Microsoft.AspNetCore.Mvc;

using WorkOrderService.Filters;
using WorkOrderService.Repositories;

namespace WorkOrderService.Controllers;

// Yalnızca ReportService çağırır; servis anahtarı ister
[ApiController]
[Route("internal/work-orders")]
[RequireServiceKey]
public class InternalWorkOrdersController : ControllerBase
{
    private readonly IWorkOrderRepository _repository;

    public InternalWorkOrdersController(IWorkOrderRepository repository)
    {
        _repository = repository;
    }

    // Saha personeli ihbarı yalnızca kendisine atanmış bir iş emri varsa görür.
    // Örnek: /internal/work-orders/assigned?reportId=a&organizationId=b&userId=c → { "assigned": true }
    [HttpGet("assigned")]
    public async Task<IActionResult> Assigned([FromQuery] Guid reportId, [FromQuery] Guid organizationId, [FromQuery] string userId)
    {
        if (reportId == Guid.Empty || organizationId == Guid.Empty || string.IsNullOrWhiteSpace(userId))
        {
            return BadRequest("reportId, organizationId ve userId zorunludur.");
        }

        return Ok(new { assigned = await _repository.IsAssignedAsync(reportId, organizationId, userId) });
    }
}
