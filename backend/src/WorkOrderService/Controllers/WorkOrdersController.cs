using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using WorkOrderService.Constants;
using WorkOrderService.DTOs;
using WorkOrderService.Services;

namespace WorkOrderService.Controllers;

// İş emirleri. Kurum ve birim token'dan gelir; başka kurumun ya da birimin iş emri 404 döner
[ApiController]
[Route("api/WorkOrders")]
[Authorize(Policy = AuthorizationPolicyNames.WorkOrderReader)]
public class WorkOrdersController : ControllerBase
{
    private readonly IWorkOrderService _workOrderService;

    public WorkOrdersController(IWorkOrderService workOrderService)
    {
        _workOrderService = workOrderService;
    }

    // Birim: kendi birimi. Saha personeli: kendine atananlar. Kurum yöneticisi: kurumun tamamı
    [HttpGet]
    public Task<IActionResult> List([FromQuery] string? status, [FromQuery] Guid? reportId)
    {
        return Handle(async actor => Ok(await _workOrderService.ListAsync(actor, status, reportId)));
    }

    // Detay ve işlem geçmişi
    [HttpGet("{workOrderId:guid}")]
    public Task<IActionResult> Get(Guid workOrderId)
    {
        return Handle(async actor => Ok(await _workOrderService.GetAsync(workOrderId, actor)));
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public Task<IActionResult> Create([FromBody] CreateWorkOrderDto dto)
    {
        return Handle(async actor =>
        {
            var workOrder = await _workOrderService.CreateAsync(dto, actor);

            return Created($"/api/WorkOrders/{workOrder.Id}", workOrder);
        });
    }

    [HttpPost("{workOrderId:guid}/status")]
    [Authorize(Policy = AuthorizationPolicyNames.WorkOrderWorker)]
    public Task<IActionResult> ChangeStatus(Guid workOrderId, [FromBody] ChangeWorkOrderStatusDto dto)
    {
        return Handle(async actor => Ok(await _workOrderService.ChangeStatusAsync(workOrderId, dto, actor)));
    }

    // Birim: ekibe ve/veya kişiye. Ekip sorumlusu (saha personeli): ekibine gelen işi ekibinden birine
    [HttpPost("{workOrderId:guid}/assign")]
    [Authorize(Policy = AuthorizationPolicyNames.WorkOrderWorker)]
    public Task<IActionResult> Assign(Guid workOrderId, [FromBody] AssignWorkOrderDto dto)
    {
        return Handle(async actor => Ok(await _workOrderService.AssignAsync(workOrderId, dto, actor, Request.Headers.Authorization.ToString())));
    }

    [HttpPost("{workOrderId:guid}/comments")]
    [Authorize(Policy = AuthorizationPolicyNames.WorkOrderWorker)]
    public Task<IActionResult> AddComment(Guid workOrderId, [FromBody] AddWorkOrderCommentDto dto)
    {
        return Handle(async actor => Ok(await _workOrderService.AddCommentAsync(workOrderId, dto, actor)));
    }

    private async Task<IActionResult> Handle(Func<Actor, Task<IActionResult>> action)
    {
        var actor = Actor.From(User);

        if (actor == null)
        {
            return Forbid();
        }

        try
        {
            return await action(actor);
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
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "İhbar, yönlendirme ya da kullanıcı servisine ulaşılamadı.");
        }
    }
}
