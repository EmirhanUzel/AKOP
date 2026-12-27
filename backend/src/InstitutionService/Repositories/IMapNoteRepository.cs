using InstitutionService.Models;

namespace InstitutionService.Repositories;

public interface IMapNoteRepository
{
    Task<List<MapNote>> GetByOrganizationIdAsync(Guid organizationId);
    Task<MapNote?> GetForUpdateAsync(Guid noteId, Guid organizationId);
    Task AddAsync(MapNote note);
    void Remove(MapNote note);
    Task SaveChangesAsync();
}
