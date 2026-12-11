using InstitutionService.DTOs;

namespace InstitutionService.Services;

public interface IDepartmentService
{
    Task<List<DepartmentResponseDto>> GetByOrganizationIdAsync(Guid organizationId);
    Task<DepartmentResponseDto> CreateAsync(Guid organizationId, CreateDepartmentDto dto);
    Task<List<ResponsibleOrganizationDto>> FindResponsibleAsync(string categoryCode, string city, string? district);
}
