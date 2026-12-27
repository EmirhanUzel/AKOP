namespace WorkOrderService.DTOs;

public class AssignWorkOrderDto
{
    // Saha personelinin kullanıcı kimliği (IdentityService) ve panelde görünecek adı
    public string UserId { get; set; } = "";
    public string Name { get; set; } = "";
}
