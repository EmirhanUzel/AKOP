namespace ReportService.Clients;

public record OrganizationInfo(Guid Id, string Name, string City, string? District);

public record DepartmentInfo(Guid Id, string Name);

public interface IOrganizationClient
{
    // Giriş yapan kurum kullanıcısının kurumu; JWT iletilir (InstitutionService GET /api/Organizations/me). Yoksa null
    Task<OrganizationInfo?> GetCurrentAsync(string authorizationHeader);

    // Giriş yapan kurum kullanıcısının kurumunun birimleri (GET /api/Organizations/me/departments)
    Task<List<DepartmentInfo>> GetOwnDepartmentsAsync(string authorizationHeader);
}
