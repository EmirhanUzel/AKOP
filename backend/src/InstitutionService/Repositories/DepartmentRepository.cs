using InstitutionService.Data;
using Microsoft.EntityFrameworkCore;
using InstitutionService.Models;

namespace InstitutionService.Repositories;

public class DepartmentRepository : IDepartmentRepository
{
    private readonly InstitutionDbContext _institutionDbContext;

    public DepartmentRepository(InstitutionDbContext institutionDbContext)
    {
        _institutionDbContext = institutionDbContext;
    }

    public async Task<List<Department>> GetByOrganizationIdAsync(Guid organizationId)
    {
        return await _institutionDbContext.Departments
            .AsNoTracking()
            .Where(department => department.OrganizationId == organizationId)
            .OrderBy(department => department.Name)
            .ToListAsync();
    }

    // shortcut: eşleşme bellekte yapılır (il/ilçe Türkçe karakterden bağımsız karşılaştırılıyor).
    // Kurum sayısı binlere çıkarsa il için normalize kolon ve indeks gerekir
    public async Task<List<Department>> GetAllWithOrganizationAsync()
    {
        return await _institutionDbContext.Departments
            .AsNoTracking()
            .Include(department => department.Organization)
            .ToListAsync();
    }

    public async Task AddAsync(Department department)
    {
        await _institutionDbContext.Departments.AddAsync(department);
        await _institutionDbContext.SaveChangesAsync();
    }

    public async Task<bool> ExistsAsync(Guid organizationId, string normalizedName)
    {
        return await _institutionDbContext.Departments
            .AnyAsync(department =>
                department.OrganizationId == organizationId &&
                department.NormalizedName == normalizedName);
    }
}
