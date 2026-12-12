namespace InstitutionService.DTOs;

// İhbardan sorumlu kurum ve o kurumda kategoriye bakan birim
public class ResponsibleOrganizationDto
{
    public Guid OrganizationId { get; set; }
    public string OrganizationName { get; set; } = "";
    public Guid DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
}
