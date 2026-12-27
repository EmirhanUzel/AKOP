using Microsoft.EntityFrameworkCore;

using InstitutionService.Data;
using InstitutionService.Models;

namespace InstitutionService.Repositories;

public class MapNoteRepository : IMapNoteRepository
{
    private readonly InstitutionDbContext _institutionDbContext;

    public MapNoteRepository(InstitutionDbContext institutionDbContext)
    {
        _institutionDbContext = institutionDbContext;
    }

    public async Task<List<MapNote>> GetByOrganizationIdAsync(Guid organizationId)
    {
        return await _institutionDbContext.MapNotes
            .AsNoTracking()
            .Where(note => note.OrganizationId == organizationId)
            .OrderBy(note => note.CreatedAt)
            .ToListAsync();
    }

    // Başka kurumun notu null döner; varlığı sızmasın
    public async Task<MapNote?> GetForUpdateAsync(Guid noteId, Guid organizationId)
    {
        return await _institutionDbContext.MapNotes
            .FirstOrDefaultAsync(note => note.Id == noteId && note.OrganizationId == organizationId);
    }

    public async Task AddAsync(MapNote note)
    {
        await _institutionDbContext.MapNotes.AddAsync(note);
        await _institutionDbContext.SaveChangesAsync();
    }

    public void Remove(MapNote note)
    {
        _institutionDbContext.MapNotes.Remove(note);
    }

    public async Task SaveChangesAsync()
    {
        await _institutionDbContext.SaveChangesAsync();
    }
}
