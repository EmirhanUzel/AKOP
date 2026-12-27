namespace ReportService.DTOs;

// WorkOrderService gönderir: tamamlanan iş emrinin kurumu ve birimi
public class ResolvedByWorkOrderDto
{
    public Guid OrganizationId { get; set; }
    public Guid DepartmentId { get; set; }
}
