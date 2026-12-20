using System.ComponentModel.DataAnnotations;

namespace RoutingService.DTOs;

public class ChangeDepartmentDto
{
    // Kurumun kendi birimlerinden biri (GET /api/Organizations/me/departments)
    [Required]
    public Guid DepartmentId { get; set; }
}
