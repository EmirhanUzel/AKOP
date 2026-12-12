using System.Text.Json;

using ReportService.Models;
using ReportService.Priority;

namespace ReportService.Tests;

public class PriorityCalculatorTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

    private static Report NewReport(
        string category,
        string? subcategory = null,
        object? answers = null,
        int ageDays = 0,
        ReportStatus status = ReportStatus.Pending)
    {
        return new Report
        {
            CategoryCode = category,
            SubcategoryCode = subcategory,
            Answers = answers == null ? null : JsonSerializer.Serialize(answers),
            CreatedAt = Now.AddDays(-ageDays),
            Status = status
        };
    }

    [Fact]
    public void EmptyReport_IsLowWithNoReasons()
    {
        var result = PriorityCalculator.Calculate(NewReport("OTHER"), 1, Now);

        Assert.Equal(0, result.Score);
        Assert.Equal(PriorityLevel.Low, result.Level);
        Assert.Equal("Düşük", result.Label);
        Assert.Empty(result.Reasons);
    }

    // Plandaki örnek: büyük çukur, trafiği engelliyor, 3 kişi bildirmiş → 15 + 20 + 10 = 45
    [Fact]
    public void LargePotholeBlockingTraffic_ThreeReporters_IsHigh()
    {
        var report = NewReport("ROAD_DAMAGE", "POTHOLE", new { SIZE = "LARGE", BLOCKS_TRAFFIC = "YES" });

        var result = PriorityCalculator.Calculate(report, 3, Now);

        Assert.Equal(45, result.Score);
        Assert.Equal(PriorityLevel.High, result.Level);
        Assert.Equal(new[] { "Trafiği engelliyor", "Büyük hasar", "3 kişi bildirdi" }, result.Reasons);
    }

    [Theory]
    [InlineData("LIGHTING", "ELECTRIC_HAZARD")]
    [InlineData("SIDEWALK", "INJURY_RISK")]
    [InlineData("PARK", "SAFETY_HAZARD")]
    [InlineData("TRAFFIC_SIGN", "AFFECTS_SAFETY")]
    public void SafetyQuestion_AddsThirty(string category, string question)
    {
        var report = NewReport(category, answers: new Dictionary<string, string> { [question] = "YES" });

        Assert.Equal(30, PriorityCalculator.Calculate(report, 1, Now).Score);
    }

    [Theory]
    [InlineData("LIGHTING", "EXPOSED_WIRE")]
    [InlineData("PARK", "FALLEN_TREE")]
    [InlineData("TRAFFIC_SIGN", "TRAFFIC_LIGHT")]
    [InlineData("WATER_LEAK", "SEWER_OVERFLOW")]
    [InlineData("ROAD_DAMAGE", "MANHOLE")]
    public void SafetySubcategory_AddsThirty(string category, string subcategory)
    {
        Assert.Equal(30, PriorityCalculator.Calculate(NewReport(category, subcategory), 1, Now).Score);
    }

    [Fact]
    public void SafetyRisk_CountsOnce()
    {
        var report = NewReport("LIGHTING", "EXPOSED_WIRE", new { ELECTRIC_HAZARD = "YES" });

        Assert.Equal(30, PriorityCalculator.Calculate(report, 1, Now).Score);
    }

    [Fact]
    public void NoAnswer_DoesNotAddPoints()
    {
        var report = NewReport("SIDEWALK", answers: new { BLOCKS_PEDESTRIANS = "NO", INJURY_RISK = "NO" });

        Assert.Equal(0, PriorityCalculator.Calculate(report, 1, Now).Score);
    }

    [Fact]
    public void BlocksPedestrians_AddsTwenty()
    {
        var report = NewReport("SIDEWALK", answers: new { BLOCKS_PEDESTRIANS = "YES" });

        var result = PriorityCalculator.Calculate(report, 1, Now);

        Assert.Equal(20, result.Score);
        Assert.Equal(new[] { "Yaya geçişini engelliyor" }, result.Reasons);
    }

    [Theory]
    [InlineData("SIZE", "LARGE", 15)]
    [InlineData("SIZE", "MEDIUM", 7)]
    [InlineData("SIZE", "SMALL", 0)]
    [InlineData("LIGHT_COUNT", "MORE_THAN_FIVE", 15)]
    [InlineData("LIGHT_COUNT", "TWO_TO_FIVE", 7)]
    [InlineData("LIGHT_COUNT", "ONE", 0)]
    public void Size(string question, string option, int expected)
    {
        var report = NewReport("ROAD_DAMAGE", answers: new Dictionary<string, string> { [question] = option });

        Assert.Equal(expected, PriorityCalculator.Calculate(report, 1, Now).Score);
    }

    [Fact]
    public void Playground_AddsTen()
    {
        var report = NewReport("PARK", answers: new { IN_PLAYGROUND = "YES" });

        Assert.Equal(10, PriorityCalculator.Calculate(report, 1, Now).Score);
    }

    [Fact]
    public void StillFlowingWithBadSmell_AddsFifteen()
    {
        var report = NewReport("WATER_LEAK", answers: new { STILL_FLOWING = "YES", BAD_SMELL = "YES" });

        Assert.Equal(15, PriorityCalculator.Calculate(report, 1, Now).Score);
    }

    [Theory]
    [InlineData("OVER_A_WEEK", 10)]
    [InlineData("FEW_DAYS", 5)]
    [InlineData("TODAY", 0)]
    public void WasteDuration(string option, int expected)
    {
        var report = NewReport("WASTE", answers: new { DURATION = option });

        Assert.Equal(expected, PriorityCalculator.Calculate(report, 1, Now).Score);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 5)]
    [InlineData(5, 20)]
    [InlineData(10, 20)]
    public void Reporters_FivePerExtraPerson_CappedAtTwenty(int reportCount, int expected)
    {
        Assert.Equal(expected, PriorityCalculator.Calculate(NewReport("OTHER"), reportCount, Now).Score);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    [InlineData(15, 15)]
    [InlineData(40, 15)]
    public void OpenDays_OnePerDay_CappedAtFifteen(int ageDays, int expected)
    {
        Assert.Equal(expected, PriorityCalculator.Calculate(NewReport("OTHER", ageDays: ageDays), 1, Now).Score);
    }

    [Fact]
    public void ResolvedReport_GetsNoOpenDays()
    {
        var report = NewReport("OTHER", ageDays: 10, status: ReportStatus.Resolved);

        Assert.Equal(0, PriorityCalculator.Calculate(report, 1, Now).Score);
    }

    // Seviye sınırları: 59 Yüksek, 60 Acil
    [Theory]
    [InlineData(0, PriorityLevel.Low)]
    [InlineData(19, PriorityLevel.Low)]
    [InlineData(20, PriorityLevel.Medium)]
    [InlineData(39, PriorityLevel.Medium)]
    [InlineData(40, PriorityLevel.High)]
    [InlineData(59, PriorityLevel.High)]
    [InlineData(60, PriorityLevel.Critical)]
    [InlineData(100, PriorityLevel.Critical)]
    public void LevelBoundaries(int score, PriorityLevel expected)
    {
        Assert.Equal(expected, PriorityCalculator.ToLevel(score));
    }

    // 30 + 20 + 15 + 10 + 20 + 15 = 110 → 100
    [Fact]
    public void Score_IsCappedAtHundred()
    {
        var report = NewReport("ROAD_DAMAGE", "MANHOLE",
            new { SIZE = "LARGE", BLOCKS_TRAFFIC = "YES", IN_PLAYGROUND = "YES" }, ageDays: 30);

        var result = PriorityCalculator.Calculate(report, 10, Now);

        Assert.Equal(100, result.Score);
        Assert.Equal(PriorityLevel.Critical, result.Level);
    }

    [Fact]
    public void InvalidAnswersJson_IsIgnored()
    {
        var report = NewReport("ROAD_DAMAGE");
        report.Answers = "{bozuk";

        Assert.Equal(0, PriorityCalculator.Calculate(report, 1, Now).Score);
    }
}
