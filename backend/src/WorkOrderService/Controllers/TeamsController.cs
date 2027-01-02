using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using WorkOrderService.Constants;
using WorkOrderService.DTOs;
using WorkOrderService.Services;

namespace WorkOrderService.Controllers;

// Saha ekipleri, üyeler ve izinler. Birim kendi ekiplerini yönetir; kurum yöneticisi kurumun tamamını izler.
// Başka kurumun ya da birimin ekibi 404
[ApiController]
[Route("api/Teams")]
public class TeamsController : ControllerBase
{
    private readonly IFieldTeamService _teamService;

    public TeamsController(IFieldTeamService teamService)
    {
        _teamService = teamService;
    }

    // "Kime atayayım": ?categoryCode=ROAD_DAMAGE verilirse o işe bakan ekipler önce, sonra en boş olanlar
    [HttpGet]
    [Authorize(Policy = AuthorizationPolicyNames.TeamReader)]
    public Task<IActionResult> List([FromQuery] string? categoryCode)
    {
        return Handle(async actor => Ok(await _teamService.ListAsync(actor, categoryCode)));
    }

    // Mobil: saha personelinin kendi ekibi, çalışma saati, kendi doluluğu ve izinleri. Ekipte değilse 404
    [HttpGet("me")]
    [Authorize(Policy = AuthorizationPolicyNames.FieldStaffOnly)]
    public Task<IActionResult> GetMine()
    {
        return Handle(async actor => Ok(await _teamService.GetMineAsync(actor)));
    }

    [HttpGet("{teamId:guid}")]
    [Authorize(Policy = AuthorizationPolicyNames.TeamReader)]
    public Task<IActionResult> Get(Guid teamId)
    {
        return Handle(async actor => Ok(await _teamService.GetAsync(teamId, actor)));
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public Task<IActionResult> Create([FromBody] CreateTeamDto dto)
    {
        return Handle(async actor =>
        {
            var team = await _teamService.CreateAsync(dto, actor, Authorization());

            return Created($"/api/Teams/{team.Id}", team);
        });
    }

    [HttpPut("{teamId:guid}")]
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public Task<IActionResult> Update(Guid teamId, [FromBody] UpdateTeamDto dto)
    {
        return Handle(async actor => Ok(await _teamService.UpdateAsync(teamId, dto, actor, Authorization())));
    }

    [HttpPost("{teamId:guid}/members")]
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public Task<IActionResult> AddMember(Guid teamId, [FromBody] AddTeamMemberDto dto)
    {
        return Handle(async actor => Ok(await _teamService.AddMemberAsync(teamId, dto, actor, Authorization())));
    }

    // Kapasite ve elle durum (Available / Unavailable + not)
    [HttpPut("{teamId:guid}/members/{userId}")]
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public Task<IActionResult> UpdateMember(Guid teamId, string userId, [FromBody] UpdateTeamMemberDto dto)
    {
        return Handle(async actor => Ok(await _teamService.UpdateMemberAsync(teamId, userId, dto, actor)));
    }

    [HttpDelete("{teamId:guid}/members/{userId}")]
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public Task<IActionResult> RemoveMember(Guid teamId, string userId)
    {
        return Handle(async actor => Ok(await _teamService.RemoveMemberAsync(teamId, userId, actor)));
    }

    // Süren ve gelecek izinler
    [HttpGet("leaves")]
    [Authorize(Policy = AuthorizationPolicyNames.TeamReader)]
    public Task<IActionResult> ListLeaves()
    {
        return Handle(async actor => Ok(await _teamService.ListLeavesAsync(actor)));
    }

    [HttpPost("leaves")]
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public Task<IActionResult> CreateLeave([FromBody] CreateLeaveDto dto)
    {
        return Handle(async actor =>
        {
            var leave = await _teamService.CreateLeaveAsync(dto, actor);

            return StatusCode(StatusCodes.Status201Created, leave);
        });
    }

    [HttpDelete("leaves/{leaveId:guid}")]
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public Task<IActionResult> DeleteLeave(Guid leaveId)
    {
        return Handle(async actor =>
        {
            await _teamService.DeleteLeaveAsync(leaveId, actor);

            return NoContent();
        });
    }

    private string Authorization() => Request.Headers.Authorization.ToString();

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
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Kullanıcı ya da kurum servisine ulaşılamadı.");
        }
    }
}
