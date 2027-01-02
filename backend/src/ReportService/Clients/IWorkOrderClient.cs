namespace ReportService.Clients;

public interface IWorkOrderClient
{
    // Kurumda bu ihbar için bu saha personeline atanmış bir iş emri var mı (WorkOrderService, servis anahtarıyla)
    Task<bool> IsAssignedAsync(Guid reportId, Guid organizationId, string userId);
}
