namespace WorkOrderService.DTOs;

public class ChangeWorkOrderStatusDto
{
    // Created, Assigned, InProgress, OnHold, Completed, Cancelled
    public string Status { get; set; } = "";

    // Beklemede ve İptal için zorunlu
    public string? Note { get; set; }
}
