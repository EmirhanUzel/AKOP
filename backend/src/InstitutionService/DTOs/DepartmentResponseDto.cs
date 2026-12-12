namespace InstitutionService.DTOs;

public class DepartmentResponseDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public List<string> CategoryCodes { get; set; } = new();
    public DateTime CreatedAt { get; set; }
}
