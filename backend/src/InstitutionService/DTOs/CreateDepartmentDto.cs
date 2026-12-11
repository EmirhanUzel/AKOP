using System.ComponentModel.DataAnnotations;

namespace InstitutionService.DTOs;

public class CreateDepartmentDto
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = "";

    // Örnek: ["ROAD_DAMAGE", "SIDEWALK"]
    [Required]
    [MinLength(1)]
    [MaxLength(20)]
    public List<string> CategoryCodes { get; set; } = new();
}
