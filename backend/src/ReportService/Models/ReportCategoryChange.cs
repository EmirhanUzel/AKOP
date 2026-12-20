namespace ReportService.Models;

// Kurumun kategori düzeltmesi: hangi ihbar, eskisi, yenisi, kim, ne zaman. Gruptaki her ihbar için ayrı kayıt
public class ReportCategoryChange
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportId { get; set; }

    public string? FromCategoryCode { get; set; }
    public string? FromSubcategoryCode { get; set; }
    public string ToCategoryCode { get; set; } = "";
    public string? ToSubcategoryCode { get; set; }

    public string ByUserId { get; set; } = "";
    public Guid ByOrganizationId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
