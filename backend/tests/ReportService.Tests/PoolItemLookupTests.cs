using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

using NetTopologySuite.Geometries;

using ReportService.Models;
using ReportService.Services;

namespace ReportService.Tests;

// GET /api/Reports/pool/{id}: tek ihbar, havuz kartıyla aynı biçim
public class PoolItemLookupTests
{
    private static readonly Reviewer Fen = new("user-1", Guid.NewGuid(), "ankara", "Çankaya Belediyesi", Guid.NewGuid());

    private readonly ReportReviewServiceTests.FakeReportRepository _repository = new();
    private readonly ReportReviewServiceTests.FakeRoutingClient _routing = new(Fen);
    private readonly ReportService.Services.ReportService _service;

    public PoolItemLookupTests()
    {
        _service = new ReportService.Services.ReportService(
            _repository, null!, null!, null!, _routing,
            new ConfigurationBuilder().Build(), NullLogger<ReportService.Services.ReportService>.Instance);
    }

    private Report Add(string city = "Ankara", Guid? rootId = null)
    {
        var report = new Report
        {
            Title = "Kızılay'da çukur",
            CategoryCode = "ROAD_DAMAGE",
            City = city,
            DuplicateOfReportId = rootId,
            Location = new Point(32.854, 39.920) { SRID = 4326 }
        };
        _repository.Reports.Add(report);
        return report;
    }

    [Fact]
    public async Task ReturnsPoolCard_WithLinkedCount()
    {
        var root = Add();
        Add(rootId: root.Id);

        var item = await _service.GetPoolItemAsync(root.Id, "Ankara");

        Assert.NotNull(item);
        Assert.Equal(root.Id, item!.Id);
        Assert.Equal(1, item.DuplicateCount);
        Assert.Single(item.SimilarReports);
    }

    [Fact]
    public async Task OtherCityLinkedOrMissing_IsNull()
    {
        var root = Add();
        var linked = Add(rootId: root.Id);
        var izmir = Add(city: "İzmir");

        Assert.Null(await _service.GetPoolItemAsync(linked.Id, "Ankara"));
        Assert.Null(await _service.GetPoolItemAsync(izmir.Id, "Ankara"));
        Assert.Null(await _service.GetPoolItemAsync(Guid.NewGuid(), "Ankara"));
    }

    [Fact]
    public async Task Department_SeesOnlyReportsRoutedToIt()
    {
        var report = Add();
        var scope = new DepartmentScope(Fen.OrganizationId, Fen.DepartmentId!.Value);

        Assert.NotNull(await _service.GetPoolItemAsync(report.Id, "Ankara", scope));

        _routing.OtherDepartment = true;
        Assert.Null(await _service.GetPoolItemAsync(report.Id, "Ankara", scope));
    }
}
