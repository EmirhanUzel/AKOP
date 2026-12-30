using System.ComponentModel.DataAnnotations;

namespace RoutingService.DTOs;

// ReportService gönderir: kurum ihbarı bir birimine atadı (karar A). Birimin kuruma ait olduğu orada doğrulanmıştır
public class AssignRouteDto
{
    [Required]
    public Guid OrganizationId { get; set; }

    [Required]
    [MaxLength(200)]
    public string OrganizationName { get; set; } = "";

    [Required]
    public Guid DepartmentId { get; set; }

    [Required]
    [MaxLength(200)]
    public string DepartmentName { get; set; } = "";

    [MaxLength(100)]
    public string ByUserId { get; set; } = "";
}
