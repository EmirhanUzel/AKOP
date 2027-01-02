namespace WorkOrderService.DTOs;

public class AssignWorkOrderDto
{
    // Ekip (GET /api/Teams). Birim işi ekibe verir; ekip sorumlusu ekibin içinde bir üyeye verir
    public Guid? TeamId { get; set; }

    // Saha personeli (GET /api/Users/my-institution/field-staff). Ekip verilmezse kişinin ekibi kullanılır.
    // Ad sunucuda alınır; Name eski istemciler için duruyor, kullanılmaz
    public string? UserId { get; set; }
    public string? Name { get; set; }
}
