namespace InstitutionService.Models;

// Kurumun ortak harita notu ("Burada kazı var, 2 hafta sürecek" gibi). Kurumun bütün hesapları görür ve düzenler
public class MapNote
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public double Latitude { get; set; }
    public double Longitude { get; set; }

    public string Text { get; set; } = "";

    public string CreatedByUserId { get; set; } = "";

    // Notu yazanın e-postası (token'da ad yok); panelde "kim yazdı" diye gösterilir
    public string CreatedByName { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Son düzenleme; hiç düzenlenmediyse null
    public DateTime? UpdatedAt { get; set; }
}
