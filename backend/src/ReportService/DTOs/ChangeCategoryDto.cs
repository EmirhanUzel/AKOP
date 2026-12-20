using System.ComponentModel.DataAnnotations;

namespace ReportService.DTOs;

public class ChangeCategoryDto
{
    [Required]
    public string CategoryCode { get; set; } = "";

    public string? SubcategoryCode { get; set; }
}

public class CategoryChangeResultDto
{
    public Guid ReportId { get; set; }
    public string CategoryCode { get; set; } = "";
    public string? SubcategoryCode { get; set; }

    // Gruptaki kaç ihbarın kategorisi değişti (ana ihbar dahil)
    public int UpdatedReportCount { get; set; }

    // Yeni kategoriye göre yönlendirme
    public RoutingDto Routing { get; set; } = new();
}
