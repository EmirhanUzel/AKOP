using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using InstitutionService.Constants;
using InstitutionService.DTOs;
using InstitutionService.Services;

namespace InstitutionService.Controllers;

// Kurumun ortak harita notları; kurumun bütün hesapları okur, ekler, düzenler ve siler
[ApiController]
[Route("api/MapNotes")]
[Authorize(Policy = AuthorizationPolicyNames.OrganizationMemberOnly)]
public class MapNotesController : ControllerBase
{
    private readonly IMapNoteService _mapNoteService;

    public MapNotesController(IMapNoteService mapNoteService)
    {
        _mapNoteService = mapNoteService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        if (!TryGetInstitutionId(out var institutionId))
        {
            return Forbid();
        }

        return Ok(await _mapNoteService.GetAsync(institutionId));
    }

    [HttpPost]
    public Task<IActionResult> Create([FromBody] SaveMapNoteDto dto)
    {
        return Handle(async institutionId =>
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
            var userName = User.FindFirstValue(ClaimTypes.Email) ?? "";
            var note = await _mapNoteService.CreateAsync(institutionId, userId, userName, dto);

            return Created($"/api/MapNotes/{note.Id}", note);
        });
    }

    [HttpPut("{noteId:guid}")]
    public Task<IActionResult> Update(Guid noteId, [FromBody] SaveMapNoteDto dto)
    {
        return Handle(async institutionId => Ok(await _mapNoteService.UpdateAsync(noteId, institutionId, dto)));
    }

    [HttpDelete("{noteId:guid}")]
    public Task<IActionResult> Delete(Guid noteId)
    {
        return Handle(async institutionId =>
        {
            await _mapNoteService.DeleteAsync(noteId, institutionId);

            return NoContent();
        });
    }

    private async Task<IActionResult> Handle(Func<Guid, Task<IActionResult>> action)
    {
        if (!TryGetInstitutionId(out var institutionId))
        {
            return Forbid();
        }

        try
        {
            return await action(institutionId);
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(exception.Message);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
    }

    private bool TryGetInstitutionId(out Guid institutionId)
    {
        return Guid.TryParse(User.FindFirst("institutionId")?.Value, out institutionId);
    }
}
