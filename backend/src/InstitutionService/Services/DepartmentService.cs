using System.Globalization;
using System.Text.RegularExpressions;

using InstitutionService.DTOs;
using InstitutionService.Matching;
using InstitutionService.Models;
using InstitutionService.Repositories;

namespace InstitutionService.Services;

public class DepartmentService : IDepartmentService
{
    // shortcut: kategori listesinin sahibi ReportService; burada yalnızca biçim kontrol edilir.
    // Web, kodları GET /api/ReportCategories listesinden seçtirir
    private static readonly Regex CategoryCodePattern = new("^[A-Z_]{2,50}$");

    private readonly IDepartmentRepository _departmentRepository;

    public DepartmentService(IDepartmentRepository departmentRepository)
    {
        _departmentRepository = departmentRepository;
    }

    public async Task<List<DepartmentResponseDto>> GetByOrganizationIdAsync(Guid organizationId)
    {
        var departments = await _departmentRepository.GetByOrganizationIdAsync(organizationId);

        return departments.Select(MapToResponse).ToList();
    }

    public async Task<DepartmentResponseDto> CreateAsync(Guid organizationId, CreateDepartmentDto dto)
    {
        var name = dto.Name.Trim();

        if (name.Length == 0)
        {
            throw new ArgumentException("Birim adı boş olamaz.");
        }

        var categoryCodes = dto.CategoryCodes
            .Select(code => code.Trim().ToUpperInvariant())
            .Distinct()
            .ToList();

        if (categoryCodes.Count == 0 || categoryCodes.Any(code => !CategoryCodePattern.IsMatch(code)))
        {
            throw new ArgumentException("Geçersiz kategori kodu.");
        }

        var normalizedName = name.ToUpper(CultureInfo.GetCultureInfo("tr-TR"));

        if (await _departmentRepository.ExistsAsync(organizationId, normalizedName))
        {
            throw new InvalidOperationException("Bu isimde bir birim zaten mevcut.");
        }

        var department = new Department
        {
            OrganizationId = organizationId,
            Name = name,
            NormalizedName = normalizedName,
            CategoryCodes = categoryCodes
        };

        await _departmentRepository.AddAsync(department);

        return MapToResponse(department);
    }

    public async Task<List<ResponsibleOrganizationDto>> FindResponsibleAsync(string categoryCode, string city, string? district)
    {
        var departments = await _departmentRepository.GetAllWithOrganizationAsync();

        return ResponsibleMatcher.Match(departments, categoryCode.Trim().ToUpperInvariant(), city, district)
            .Select(department => new ResponsibleOrganizationDto
            {
                OrganizationId = department.OrganizationId,
                OrganizationName = department.Organization.Name,
                DepartmentId = department.Id,
                DepartmentName = department.Name
            })
            .ToList();
    }

    private static DepartmentResponseDto MapToResponse(Department department)
    {
        return new DepartmentResponseDto
        {
            Id = department.Id,
            Name = department.Name,
            CategoryCodes = department.CategoryCodes,
            CreatedAt = department.CreatedAt
        };
    }
}
