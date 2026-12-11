using System.Text.Json.Serialization;

namespace InstitutionService.Models;

// Kurumun birimi, örnek: "Fen İşleri Müdürlüğü" → ROAD_DAMAGE, SIDEWALK. İhbar bu kategori kodlarına göre birime yönlendirilir
public class Department
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string Name { get; set; } = "";

    [JsonIgnore]
    public string NormalizedName { get; set; } = "";

    // ReportService'teki kategori kodları; veritabanında text[]
    public List<string> CategoryCodes { get; set; } = new();

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
