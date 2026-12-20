namespace RoutingService.Clients;

public record ResponsibleOrganization(Guid OrganizationId, string OrganizationName, Guid DepartmentId, string DepartmentName);

public record DepartmentInfo(Guid Id, string Name);

public interface IInstitutionClient
{
    // Giriş yapan kurum kullanıcısının kurumunun birimleri; kullanıcının JWT'si iletilir (GET /api/Organizations/me/departments)
    Task<List<DepartmentInfo>> GetOwnDepartmentsAsync(string authorizationHeader, CancellationToken cancellationToken = default);

    // İhbarın kategorisine, iline ve ilçesine göre sorumlu kurumlar (InstitutionService, servis anahtarıyla)
    Task<List<ResponsibleOrganization>> GetResponsibleAsync(
        string categoryCode,
        string city,
        string? district,
        CancellationToken cancellationToken = default);
}
