using System.Text.Json;

using ReportService.Models;

namespace ReportService.Priority;

public enum PriorityLevel
{
    Low,
    Medium,
    High,
    Critical
}

public record PriorityResult(int Score, PriorityLevel Level, string Label, IReadOnlyList<string> Reasons);

// Açıklanabilir öncelik: her kural puan ve gerekçe ekler, toplam 0–100 arasına sıkıştırılır.
// Ön proje "nihai ağırlıklar sabitlenmemiştir" diyor; ağırlıklar bu yüzden tek yerde, aşağıdaki sabitlerde durur.
// Puan kaydedilmez, okurken hesaplanır: açık kalma süresi zamanla değişir.
// shortcut: havuz binlerce kayda çıkınca puan kolonu ve periyodik güncelleme gerekecek
public static class PriorityCalculator
{
    private const int SafetyRisk = 30;
    private const int BlocksUsage = 20;
    private const int LargeSize = 15;
    private const int MediumSize = 7;
    private const int MaxSize = 15;
    private const int InPlayground = 10;
    private const int StillFlowing = 10;
    private const int OverAWeek = 10;
    private const int FewDays = 5;
    private const int BadSmell = 5;
    private const int PerExtraReporter = 5;
    private const int MaxReporters = 20;
    private const int PerOpenDay = 1;
    private const int MaxOpenDays = 15;

    private static readonly string[] SafetyQuestions = { "ELECTRIC_HAZARD", "INJURY_RISK", "SAFETY_HAZARD", "AFFECTS_SAFETY" };
    private static readonly string[] SafetySubcategories = { "EXPOSED_WIRE", "FALLEN_TREE", "TRAFFIC_LIGHT", "SEWER_OVERFLOW", "MANHOLE" };

    // reportCount: bu sorunu bildiren toplam kişi, ana ihbar dahil
    public static PriorityResult Calculate(Report report, int reportCount, DateTime now)
    {
        var answers = ParseAnswers(report.Answers);
        var score = 0;
        var reasons = new List<string>();

        void Add(int points, string reason)
        {
            score += points;
            reasons.Add(reason);
        }

        bool Yes(string questionCode) => answers.GetValueOrDefault(questionCode) == "YES";

        if (SafetyQuestions.Any(Yes) || SafetySubcategories.Contains(report.SubcategoryCode))
        {
            Add(SafetyRisk, "Güvenlik riski var");
        }

        if (Yes("BLOCKS_TRAFFIC"))
        {
            Add(BlocksUsage, "Trafiği engelliyor");
        }
        else if (Yes("BLOCKS_PEDESTRIANS"))
        {
            Add(BlocksUsage, "Yaya geçişini engelliyor");
        }

        var size = 0;
        string? sizeReason = null;

        switch (answers.GetValueOrDefault("SIZE"))
        {
            case "LARGE": size += LargeSize; sizeReason = "Büyük hasar"; break;
            case "MEDIUM": size += MediumSize; sizeReason = "Orta büyüklükte hasar"; break;
        }

        switch (answers.GetValueOrDefault("LIGHT_COUNT"))
        {
            case "MORE_THAN_FIVE": size += LargeSize; sizeReason = "5'ten fazla lamba yanmıyor"; break;
            case "TWO_TO_FIVE": size += MediumSize; sizeReason = "Birden fazla lamba yanmıyor"; break;
        }

        if (sizeReason != null)
        {
            Add(Math.Min(size, MaxSize), sizeReason);
        }

        if (Yes("IN_PLAYGROUND"))
        {
            Add(InPlayground, "Çocuk oyun alanında");
        }

        if (Yes("STILL_FLOWING"))
        {
            Add(StillFlowing, "Su akmaya devam ediyor");
        }

        switch (answers.GetValueOrDefault("DURATION"))
        {
            case "OVER_A_WEEK": Add(OverAWeek, "Bir haftadan uzun süredir orada"); break;
            case "FEW_DAYS": Add(FewDays, "Birkaç gündür orada"); break;
        }

        if (Yes("BAD_SMELL"))
        {
            Add(BadSmell, "Kötü koku var");
        }

        if (reportCount > 1)
        {
            Add(Math.Min(PerExtraReporter * (reportCount - 1), MaxReporters), $"{reportCount} kişi bildirdi");
        }

        if (report.Status != ReportStatus.Resolved)
        {
            var openDays = (int)(now - report.CreatedAt).TotalDays;

            if (openDays > 0)
            {
                Add(Math.Min(PerOpenDay * openDays, MaxOpenDays), $"{openDays} gündür açık");
            }
        }

        score = Math.Clamp(score, 0, 100);
        var level = ToLevel(score);

        return new PriorityResult(score, level, Label(level), reasons);
    }

    public static PriorityLevel ToLevel(int score)
    {
        return score switch
        {
            >= 60 => PriorityLevel.Critical,
            >= 40 => PriorityLevel.High,
            >= 20 => PriorityLevel.Medium,
            _ => PriorityLevel.Low
        };
    }

    public static string Label(PriorityLevel level)
    {
        return level switch
        {
            PriorityLevel.Critical => "Acil",
            PriorityLevel.High => "Yüksek",
            PriorityLevel.Medium => "Orta",
            _ => "Düşük"
        };
    }

    // Cevaplar oluşturulurken doğrulandı; okunamazsa cevapsız sayılır, öncelik yine hesaplanır
    private static Dictionary<string, string> ParseAnswers(string? answersJson)
    {
        if (string.IsNullOrWhiteSpace(answersJson))
        {
            return new Dictionary<string, string>();
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(answersJson) ?? new Dictionary<string, string>();
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>();
        }
    }
}
