namespace WorkOrderService.DTOs;

public class CreateWorkOrderDto
{
    public Guid ReportId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public DateTime? DueAt { get; set; }
}
