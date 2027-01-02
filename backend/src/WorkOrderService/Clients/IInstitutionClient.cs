namespace WorkOrderService.Clients;

public record DepartmentInfo(Guid Id, string Name, List<string> CategoryCodes);

public interface IInstitutionClient
{
    // Giriş yapan kullanıcının kurumunun birimleri; JWT iletilir (GET /api/Organizations/me/departments)
    Task<List<DepartmentInfo>> GetOwnDepartmentsAsync(string authorizationHeader);
}
