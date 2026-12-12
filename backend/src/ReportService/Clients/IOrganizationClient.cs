namespace ReportService.Clients;

public record OrganizationInfo(Guid Id, string Name, string City, string? District);

public interface IOrganizationClient
{
    // Giriş yapan kurum kullanıcısının kurumu; JWT iletilir (InstitutionService GET /api/Organizations/me). Yoksa null
    Task<OrganizationInfo?> GetCurrentAsync(string authorizationHeader);
}
