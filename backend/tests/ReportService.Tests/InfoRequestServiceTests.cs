using System.Text;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

using ReportService.DTOs;
using ReportService.Models;
using ReportService.Services;
using ReportService.Storage;

namespace ReportService.Tests;

public class InfoRequestServiceTests
{
    private const string Citizen = "citizen-1";
    private static readonly Reviewer Cankaya = new("user-1", Guid.NewGuid(), "ankara", "Çankaya Belediyesi", Guid.NewGuid());

    private readonly ReportReviewServiceTests.FakeReportRepository _repository = new();
    private readonly FakeFileStorage _storage = new();
    private readonly ReportReviewServiceTests.FakeRoutingClient _routing = new(Cankaya);
    private readonly InfoRequestService _service;

    public InfoRequestServiceTests()
    {
        _service = new InfoRequestService(_repository, _storage, _routing, NullLogger<InfoRequestService>.Instance);
    }

    private Report Add(string city = "Ankara", ReportStatus status = ReportStatus.Pending)
    {
        var report = new Report { CitizenId = Citizen, CategoryCode = "ROAD_DAMAGE", City = city, Status = status };
        _repository.Reports.Add(report);
        return report;
    }

    private static IFormFile Jpeg()
    {
        var bytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46, 0, 1 };
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "Files", "a.jpg");
    }

    private static IFormFile Text()
    {
        var bytes = Encoding.UTF8.GetBytes("bu bir fotoğraf değil");
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "Files", "a.jpg");
    }

    private Task<InfoRequestDto> Ask(Report report, string question = "Çukurun yakından fotoğrafını ekler misiniz?")
        => _service.RequestAsync(report.Id, question, Cankaya);

    private Task<InfoRequestDto> Answer(Report report, Guid requestId, string text = "Ekledim, yaklaşık 1 metre.", params IFormFile[] files)
        => _service.AnswerAsync(report.Id, requestId, Citizen, new AnswerInfoRequestDto { Answer = text, Files = files.ToList() });

    [Fact]
    public async Task Request_IsOpen_WithOrganizationName()
    {
        var report = Add();

        var result = await Ask(report);

        Assert.Equal("Open", result.Status);
        Assert.Equal("Çankaya Belediyesi", result.OrganizationName);
        Assert.Equal(Cankaya.OrganizationId, Assert.Single(_repository.InfoRequests).OrganizationId);
    }

    [Theory]
    [InlineData("Foto?")]
    [InlineData("          kısa      ")]
    public async Task Request_TooShortQuestion_Is400(string question)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Ask(Add(), question));
    }

    [Fact]
    public async Task Request_WhileOneIsOpen_Is409()
    {
        var report = Add();
        await Ask(report);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Ask(report));
    }

    [Fact]
    public async Task Request_AfterAnswer_IsAllowed()
    {
        var report = Add();
        await Answer(report, (await Ask(report)).Id);

        var second = await Ask(report, "Kaldırıma taşıyor mu, bir fotoğraf daha rica ederiz.");

        Assert.Equal("Open", second.Status);
        Assert.Equal(2, _repository.InfoRequests.Count);
    }

    [Fact]
    public async Task Request_ResolvedReport_Is409()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Ask(Add(status: ReportStatus.Resolved)));
    }

    [Fact]
    public async Task Request_OtherCity_IsNotFound()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Ask(Add(city: "İzmir")));
    }

    [Fact]
    public async Task Answer_WithPhoto_ClosesRequest_AndAddsImageToReport()
    {
        var report = Add();
        var request = await Ask(report);

        var result = await Answer(report, request.Id, "Fotoğrafı ekledim.", Jpeg());

        Assert.Equal("Answered", result.Status);
        Assert.Equal("Fotoğrafı ekledim.", result.Answer);
        var image = Assert.Single(_repository.Images);
        Assert.Equal(report.Id, image.ReportId);
        Assert.Equal(request.Id, image.InfoRequestId);
        Assert.Null(image.Embedding);
        Assert.Equal(new[] { $"/api/Reports/{report.Id}/images/{image.Id}" }, result.AnswerImageUrls);
        Assert.Single(_storage.Saved);
    }

    [Fact]
    public async Task Answer_Twice_Is409()
    {
        var report = Add();
        var request = await Ask(report);
        await Answer(report, request.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Answer(report, request.Id));
    }

    [Fact]
    public async Task Answer_SomeoneElsesReport_IsNotFound()
    {
        var report = Add();
        var request = await Ask(report);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.AnswerAsync(
            report.Id, request.Id, "baska-vatandas", new AnswerInfoRequestDto { Answer = "Merhaba" }));
    }

    [Fact]
    public async Task Answer_RequestOfAnotherReport_IsNotFound()
    {
        var other = Add();
        var request = await Ask(other);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => Answer(Add(), request.Id));
    }

    [Fact]
    public async Task Answer_TooManyOrInvalidPhotos_Is400_NothingSaved()
    {
        var report = Add();
        var request = await Ask(report);

        await Assert.ThrowsAsync<ArgumentException>(() => Answer(report, request.Id, "Fotoğraflar", Jpeg(), Jpeg(), Jpeg(), Jpeg()));
        await Assert.ThrowsAsync<ArgumentException>(() => Answer(report, request.Id, "Fotoğraf", Text()));
        Assert.Empty(_storage.Saved);
        Assert.Null(_repository.InfoRequests.Single().AnsweredAt);
    }

    [Fact]
    public async Task Answer_SaveFails_DeletesWrittenFiles()
    {
        var report = Add();
        var request = await Ask(report);
        _repository.FailNextSave = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => Answer(report, request.Id, "Fotoğraf", Jpeg()));

        Assert.Empty(_storage.Saved);
    }

    [Fact]
    public async Task Organization_SeesAnswer_WithPoolImageUrls()
    {
        var report = Add();
        var request = await Ask(report);
        await Answer(report, request.Id, "Fotoğrafı ekledim.", Jpeg());

        var list = await _service.GetForOrganizationAsync(report.Id, Cankaya);

        var item = Assert.Single(list);
        Assert.Equal("Fotoğrafı ekledim.", item.Answer);
        Assert.StartsWith($"/api/Reports/pool/{report.Id}/images/", Assert.Single(item.AnswerImageUrls));
    }

    [Fact]
    public async Task Request_ByOrganizationManagerOrOtherDepartment_IsRejected()
    {
        var report = Add();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _service.RequestAsync(report.Id, "Çukur tam olarak nerede?", Cankaya with { DepartmentId = null }));

        _routing.OtherDepartment = true;
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.RequestAsync(report.Id, "Çukur tam olarak nerede?", Cankaya));
    }

    private class FakeFileStorage : IFileStorage
    {
        public HashSet<string> Saved { get; } = new();

        public Task SaveAsync(string key, Stream content) { Saved.Add(key); return Task.CompletedTask; }
        public Task<Stream?> OpenReadAsync(string key) => Task.FromResult<Stream?>(null);
        public Task DeleteAsync(string key) { Saved.Remove(key); return Task.CompletedTask; }
    }
}
