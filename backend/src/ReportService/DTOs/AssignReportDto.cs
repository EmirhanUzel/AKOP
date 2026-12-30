using System.ComponentModel.DataAnnotations;

namespace ReportService.DTOs;

public class AssignReportDto
{
    // Kurumun kendi birimlerinden biri (GET /api/Organizations/me/departments)
    [Required]
    public Guid DepartmentId { get; set; }
}
