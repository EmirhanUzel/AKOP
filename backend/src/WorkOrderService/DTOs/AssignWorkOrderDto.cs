namespace WorkOrderService.DTOs;

public class AssignWorkOrderDto
{
    // Saha personelinin kullanıcı kimliği (GET /api/Users/my-institution/field-staff). Ad sunucuda oradan alınır;
    // Name eski istemciler için duruyor, kullanılmaz
    public string UserId { get; set; } = "";
    public string? Name { get; set; }
}
