using System.ComponentModel.DataAnnotations;

namespace RoutingService.DTOs;

// ReportService ihbarı kaydettikten sonra gönderir
public class CreateRouteDto
{
    [Required]
    public Guid ReportId { get; set; }

    [MaxLength(50)]
    public string? CategoryCode { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    [MaxLength(100)]
    public string? District { get; set; }
}
