using InstitutionService.DTOs;
using InstitutionService.Models;
using InstitutionService.Repositories;
using InstitutionService.Services;

namespace InstitutionService.Tests;

public class MapNoteServiceTests
{
    private static readonly Guid Cankaya = Guid.NewGuid();
    private static readonly Guid Buyuksehir = Guid.NewGuid();

    private readonly FakeMapNoteRepository _repository = new();
    private readonly MapNoteService _service;

    public MapNoteServiceTests()
    {
        _service = new MapNoteService(_repository);
    }

    private static SaveMapNoteDto Note(string text = "Kazı çalışması var, 2 hafta sürecek", double latitude = 39.92, double longitude = 32.85)
        => new() { Latitude = latitude, Longitude = longitude, Text = text };

    [Fact]
    public async Task Create_TrimsText_AndListsOnlyOwnOrganization()
    {
        var created = await _service.CreateAsync(Cankaya, "user-1", "cankaya.yonetici@akop.test", Note("  Kazı var  "));
        await _service.CreateAsync(Buyuksehir, "user-2", "buyuksehir@akop.test", Note());

        Assert.Equal("Kazı var", created.Text);
        Assert.Equal("cankaya.yonetici@akop.test", created.CreatedByName);
        Assert.Null(created.UpdatedAt);
        Assert.Equal(created.Id, Assert.Single(await _service.GetAsync(Cankaya)).Id);
    }

    [Theory]
    [InlineData("   ", 39.92, 32.85)]
    [InlineData("Not", 91, 32.85)]
    [InlineData("Not", 39.92, -181)]
    [InlineData("Not", double.NaN, 32.85)]
    public async Task Create_Invalid_IsRejected(string text, double latitude, double longitude)
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.CreateAsync(Cankaya, "user-1", "x", Note(text, latitude, longitude)));
        Assert.Empty(_repository.Notes);
    }

    [Fact]
    public async Task Create_TextLimitIs300()
    {
        await _service.CreateAsync(Cankaya, "user-1", "x", Note(new string('a', 300)));

        await Assert.ThrowsAsync<ArgumentException>(() => _service.CreateAsync(Cankaya, "user-1", "x", Note(new string('a', 301))));
    }

    [Fact]
    public async Task Update_ChangesTextAndLocation_KeepsAuthor()
    {
        var created = await _service.CreateAsync(Cankaya, "user-1", "yazan@akop.test", Note());

        var updated = await _service.UpdateAsync(created.Id, Cankaya, Note("Kazı bitti", 39.93, 32.86));

        Assert.Equal("Kazı bitti", updated.Text);
        Assert.Equal(39.93, updated.Latitude);
        Assert.Equal("yazan@akop.test", updated.CreatedByName);
        Assert.NotNull(updated.UpdatedAt);
    }

    [Fact]
    public async Task OtherOrganizationsNote_IsNotFound()
    {
        var created = await _service.CreateAsync(Cankaya, "user-1", "x", Note());

        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.UpdateAsync(created.Id, Buyuksehir, Note("Değişti")));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.DeleteAsync(created.Id, Buyuksehir));
        Assert.Single(_repository.Notes);
    }

    [Fact]
    public async Task Delete_RemovesNote()
    {
        var created = await _service.CreateAsync(Cankaya, "user-1", "x", Note());

        await _service.DeleteAsync(created.Id, Cankaya);

        Assert.Empty(await _service.GetAsync(Cankaya));
    }

    private class FakeMapNoteRepository : IMapNoteRepository
    {
        public List<MapNote> Notes { get; } = new();

        public Task<List<MapNote>> GetByOrganizationIdAsync(Guid organizationId)
            => Task.FromResult(Notes.Where(note => note.OrganizationId == organizationId).OrderBy(note => note.CreatedAt).ToList());

        public Task<MapNote?> GetForUpdateAsync(Guid noteId, Guid organizationId)
            => Task.FromResult(Notes.FirstOrDefault(note => note.Id == noteId && note.OrganizationId == organizationId));

        public Task AddAsync(MapNote note)
        {
            Notes.Add(note);
            return Task.CompletedTask;
        }

        public void Remove(MapNote note) => Notes.Remove(note);

        public Task SaveChangesAsync() => Task.CompletedTask;
    }
}
