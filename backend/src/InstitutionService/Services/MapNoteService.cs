using InstitutionService.DTOs;
using InstitutionService.Models;
using InstitutionService.Repositories;

namespace InstitutionService.Services;

// Kurumun ortak harita notları. Kurum token'daki institutionId'den gelir; başka kurumun notu "bulunamadı" sayılır
public class MapNoteService : IMapNoteService
{
    public const int MaxTextLength = 300;

    private readonly IMapNoteRepository _mapNoteRepository;

    public MapNoteService(IMapNoteRepository mapNoteRepository)
    {
        _mapNoteRepository = mapNoteRepository;
    }

    public async Task<List<MapNoteResponseDto>> GetAsync(Guid organizationId)
    {
        var notes = await _mapNoteRepository.GetByOrganizationIdAsync(organizationId);

        return notes.Select(MapToResponse).ToList();
    }

    public async Task<MapNoteResponseDto> CreateAsync(Guid organizationId, string userId, string userName, SaveMapNoteDto dto)
    {
        var text = Validate(dto);

        var note = new MapNote
        {
            OrganizationId = organizationId,
            Latitude = dto.Latitude,
            Longitude = dto.Longitude,
            Text = text,
            CreatedByUserId = userId,
            CreatedByName = userName
        };

        await _mapNoteRepository.AddAsync(note);

        return MapToResponse(note);
    }

    public async Task<MapNoteResponseDto> UpdateAsync(Guid noteId, Guid organizationId, SaveMapNoteDto dto)
    {
        var text = Validate(dto);
        var note = await GetOwnAsync(noteId, organizationId);

        note.Latitude = dto.Latitude;
        note.Longitude = dto.Longitude;
        note.Text = text;
        note.UpdatedAt = DateTime.UtcNow;

        await _mapNoteRepository.SaveChangesAsync();

        return MapToResponse(note);
    }

    public async Task DeleteAsync(Guid noteId, Guid organizationId)
    {
        var note = await GetOwnAsync(noteId, organizationId);

        _mapNoteRepository.Remove(note);
        await _mapNoteRepository.SaveChangesAsync();
    }

    private async Task<MapNote> GetOwnAsync(Guid noteId, Guid organizationId)
    {
        return await _mapNoteRepository.GetForUpdateAsync(noteId, organizationId)
            ?? throw new KeyNotFoundException("Not bulunamadı.");
    }

    // Kırpılmış metni döner
    private static string Validate(SaveMapNoteDto dto)
    {
        var text = (dto.Text ?? "").Trim();

        if (text.Length == 0)
        {
            throw new ArgumentException("Not boş olamaz.");
        }

        if (text.Length > MaxTextLength)
        {
            throw new ArgumentException($"Not en fazla {MaxTextLength} karakter olabilir.");
        }

        if (dto.Latitude is < -90 or > 90 || dto.Longitude is < -180 or > 180
            || double.IsNaN(dto.Latitude) || double.IsNaN(dto.Longitude))
        {
            throw new ArgumentException("Konum geçersiz.");
        }

        return text;
    }

    private static MapNoteResponseDto MapToResponse(MapNote note)
    {
        return new MapNoteResponseDto
        {
            Id = note.Id,
            Latitude = note.Latitude,
            Longitude = note.Longitude,
            Text = note.Text,
            CreatedByName = note.CreatedByName,
            CreatedAt = note.CreatedAt,
            UpdatedAt = note.UpdatedAt
        };
    }
}
