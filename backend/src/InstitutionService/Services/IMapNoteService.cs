using InstitutionService.DTOs;

namespace InstitutionService.Services;

public interface IMapNoteService
{
    Task<List<MapNoteResponseDto>> GetAsync(Guid organizationId);
    Task<MapNoteResponseDto> CreateAsync(Guid organizationId, string userId, string userName, SaveMapNoteDto dto);
    Task<MapNoteResponseDto> UpdateAsync(Guid noteId, Guid organizationId, SaveMapNoteDto dto);
    Task DeleteAsync(Guid noteId, Guid organizationId);
}
