using NetTopologySuite.Geometries;

using ReportService.Models;
using ReportService.Services;

namespace ReportService.Tests;

public class PoolItemsTests
{
    private static Report Make(double latitude, double longitude, ReportStatus status = ReportStatus.Pending,
        DateTime? createdAt = null, params float[][] embeddings)
    {
        var report = new Report
        {
            Title = "Çukur",
            CitizenId = "citizen",
            Latitude = latitude,
            Longitude = longitude,
            Location = new Point(longitude, latitude) { SRID = 4326 },
            Status = status,
            CreatedAt = createdAt ?? DateTime.UtcNow
        };
        report.Images = embeddings.Select(embedding => new ReportImage { ReportId = report.Id, Embedding = embedding }).ToList();
        return report;
    }

    [Fact]
    public void SimilarReports_DistanceSimilarityAndOrder()
    {
        var root = Make(39.92000, 32.85000, embeddings: new[] { new[] { 1f, 0f } });
        var near = Make(39.92008, 32.85000, createdAt: DateTime.UtcNow.AddHours(-1), embeddings: new[] { new[] { 0.6f, 0.8f }, new[] { 0.96f, 0.28f } });
        var older = Make(39.92000, 32.85010, createdAt: DateTime.UtcNow.AddHours(-2));

        var items = PoolItems.SimilarReports(root, new[] { near, older });

        Assert.Equal(new[] { older.Id, near.Id }, items.Select(item => item.Id));
        Assert.Equal(9, items[1].DistanceMeters);
        Assert.Equal(0.96, items[1].Similarity);
        Assert.Null(items[0].Similarity);
    }

    [Fact]
    public void SimilarReports_StatusComesFromRoot_ExceptResolved()
    {
        var inProgress = Make(39.92, 32.85, ReportStatus.InProgress);
        var resolvedRoot = Make(39.92, 32.85, ReportStatus.Resolved);
        var linked = Make(39.92, 32.85);

        Assert.Equal("InProgress", PoolItems.SimilarReports(inProgress, new[] { linked }).Single().Status);
        Assert.Equal("Pending", PoolItems.SimilarReports(resolvedRoot, new[] { linked }).Single().Status);
    }

    [Fact]
    public void SimilarReports_NoLinked_IsEmpty()
    {
        Assert.Empty(PoolItems.SimilarReports(Make(39.92, 32.85), Array.Empty<Report>()));
    }
}
