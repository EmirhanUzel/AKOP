using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using RoutingService.Constants;
using RoutingService.DTOs;
using RoutingService.Services;

namespace RoutingService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CandidatesController : ControllerBase
{
    private readonly ICandidateService _candidateService;

    public CandidatesController(ICandidateService candidateService)
    {
        _candidateService = candidateService;
    }

    // Kurum ve birim token'dan okunur; istemci başka kurumun ya da birimin adaylarını isteyemez.
    // Kurum yöneticisi kurumun tamamını, birim hesabı yalnızca kendi birimini görür
    [HttpGet("mine")]
    [Authorize(Policy = AuthorizationPolicyNames.OrganizationMemberOnly)]
    public async Task<IActionResult> GetMine()
    {
        if (!TryGetInstitutionId(out var institutionId))
        {
            return Forbid();
        }

        Guid? departmentId = null;

        if (User.IsInRole(RoleNames.DepartmentManager))
        {
            if (!TryGetDepartmentId(out var ownDepartment))
            {
                return Forbid();
            }

            departmentId = ownDepartment;
        }

        return Ok(await _candidateService.GetMineAsync(institutionId, departmentId));
    }

    // Üstlenme ve ret birimin kararı; kurum yöneticisi yalnızca dağıtır
    [HttpPost("{id:guid}/accept")]
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public async Task<IActionResult> Accept(Guid id)
    {
        if (!TryGetInstitutionId(out var institutionId) || !TryGetDepartmentId(out var departmentId))
        {
            return Forbid();
        }

        return await Decide(() => _candidateService.AcceptAsync(id, institutionId, departmentId, UserId()));
    }

    [HttpPost("{id:guid}/reject")]
    [Authorize(Policy = AuthorizationPolicyNames.DepartmentManagerOnly)]
    public async Task<IActionResult> Reject(Guid id, [FromBody] RejectCandidateDto dto)
    {
        if (!TryGetInstitutionId(out var institutionId) || !TryGetDepartmentId(out var departmentId))
        {
            return Forbid();
        }

        return await Decide(() => _candidateService.RejectAsync(id, institutionId, departmentId, UserId(), dto.Reason));
    }

    [HttpPost("{id:guid}/department")]
    [Authorize(Policy = AuthorizationPolicyNames.OrganizationManagerOnly)]
    public async Task<IActionResult> ChangeDepartment(Guid id, [FromBody] ChangeDepartmentDto dto)
    {
        if (!TryGetInstitutionId(out var institutionId))
        {
            return Forbid();
        }

        try
        {
            return await Decide(() => _candidateService.ChangeDepartmentAsync(
                id, institutionId, UserId(), dto.DepartmentId, Request.Headers.Authorization.ToString()));
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Kurum birimleri alınamadı.");
        }
    }

    private async Task<IActionResult> Decide(Func<Task<CandidateResponseDto>> decision)
    {
        try
        {
            return Ok(await decision());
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

    private bool TryGetInstitutionId(out Guid institutionId)
    {
        return Guid.TryParse(User.FindFirst("institutionId")?.Value, out institutionId);
    }

    private bool TryGetDepartmentId(out Guid departmentId)
    {
        return Guid.TryParse(User.FindFirst("departmentId")?.Value, out departmentId);
    }

    private string UserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    }
}
