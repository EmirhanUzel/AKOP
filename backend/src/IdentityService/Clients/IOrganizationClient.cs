namespace IdentityService.Clients;

public interface IOrganizationClient
{
    Task<bool> ExistsAsync(
        Guid institutionId,
        string authorizationHeader,
        CancellationToken cancellationToken = default
    );

    Task<bool> CurrentOrganizationExistsAsync(
        string authorizationHeader,
        CancellationToken cancellationToken = default
    );

    // Birim, isteği yapan kurum yöneticisinin kurumuna mı ait (InstitutionService'teki kendi birim listesinden)
    Task<bool> OwnDepartmentExistsAsync(
        Guid departmentId,
        string authorizationHeader,
        CancellationToken cancellationToken = default
    );
}
