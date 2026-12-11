namespace RoutingService.Clients;

public record ResponsibleOrganization(Guid OrganizationId, string OrganizationName, Guid DepartmentId, string DepartmentName);

public interface IInstitutionClient
{
    // İhbarın kategorisine, iline ve ilçesine göre sorumlu kurumlar (InstitutionService, servis anahtarıyla)
    Task<List<ResponsibleOrganization>> GetResponsibleAsync(
        string categoryCode,
        string city,
        string? district,
        CancellationToken cancellationToken = default);
}
