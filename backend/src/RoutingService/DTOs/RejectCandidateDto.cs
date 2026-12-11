using System.ComponentModel.DataAnnotations;

namespace RoutingService.DTOs;

public class RejectCandidateDto
{
    [Required]
    [MaxLength(1000)]
    public string Reason { get; set; } = "";
}
