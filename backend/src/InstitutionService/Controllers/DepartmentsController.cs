using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using InstitutionService.Constants;
using InstitutionService.DTOs;
using InstitutionService.Filters;
using InstitutionService.Services;

namespace InstitutionService.Controllers;

[ApiController]
[Route("api/Organizations")]
public class DepartmentsController : ControllerBase
{
    private readonly IDepartmentService _departmentService;

    public DepartmentsController(IDepartmentService departmentService)
    {
        _departmentService = departmentService;
    }

    [HttpGet("me/departments")]
    [Authorize(Policy = AuthorizationPolicyNames.OrganizationMemberOnly)]
    public async Task<IActionResult> GetMyDepartments()
    {
        if (!TryGetInstitutionId(out var institutionId))
        {
            return Forbid();
        }

        return Ok(await _departmentService.GetByOrganizationIdAsync(institutionId));
    }

    [HttpPost("me/departments")]
    [Authorize(Policy = AuthorizationPolicyNames.OrganizationManagerOnly)]
    public async Task<IActionResult> CreateMyDepartment([FromBody] CreateDepartmentDto dto)
    {
        if (!TryGetInstitutionId(out var institutionId))
        {
            return Forbid();
        }

        try
        {
            var result = await _departmentService.CreateAsync(institutionId, dto);

            return Created($"/api/Organizations/me/departments/{result.Id}", result);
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

    // Servisler arası: RoutingService ihbarın sorumlu kurumlarını buradan alır
    [HttpGet("responsible")]
    [RequireServiceKey]
    public async Task<IActionResult> GetResponsible(
        [FromQuery] string category,
        [FromQuery] string city,
        [FromQuery] string? district)
    {
        if (string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(city))
        {
            return BadRequest("Kategori ve il zorunludur.");
        }

        return Ok(await _departmentService.FindResponsibleAsync(category, city, district));
    }

    private bool TryGetInstitutionId(out Guid institutionId)
    {
        return Guid.TryParse(User.FindFirst("institutionId")?.Value, out institutionId);
    }
}
