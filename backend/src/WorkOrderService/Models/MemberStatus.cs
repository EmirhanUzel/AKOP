namespace WorkOrderService.Models;

public enum MemberStatus
{
    // Sahada, iş alabilir
    Available,

    // Geçici olarak iş alamaz (neden StatusNote'ta); izin değil, izin StaffLeave ile girilir
    Unavailable
}
