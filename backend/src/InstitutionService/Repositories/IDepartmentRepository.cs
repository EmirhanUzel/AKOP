using InstitutionService.Models;

namespace InstitutionService.Repositories;

public interface IDepartmentRepository
{
    Task<List<Department>> GetByOrganizationIdAsync(Guid organizationId);
    Task<List<Department>> GetAllWithOrganizationAsync();
    Task AddAsync(Department department);
    Task<bool> ExistsAsync(Guid organizationId, string normalizedName);
}
