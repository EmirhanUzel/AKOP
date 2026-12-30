namespace WorkOrderService.Clients;

public record FieldStaff(string Id, string FullName);

public interface IIdentityClient
{
    // Giriş yapan kullanıcının kurumunun saha personeli; JWT iletilir (GET /api/Users/my-institution/field-staff)
    Task<List<FieldStaff>> GetFieldStaffAsync(string authorizationHeader);
}
