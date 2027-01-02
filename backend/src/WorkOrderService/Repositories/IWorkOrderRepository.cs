using WorkOrderService.Models;

namespace WorkOrderService.Repositories;

public interface IWorkOrderRepository
{
    Task<bool> HasOpenForReportAsync(Guid reportId);

    // Kurumda bu ihbar için bu kişiye atanmış (açık ya da kapanmış) bir iş emri var mı
    Task<bool> IsAssignedAsync(Guid reportId, Guid organizationId, string userId);
    Task<List<WorkOrder>> ListAsync(Guid organizationId, Guid? departmentId, string? assignedToUserId, WorkOrderStatus? status, Guid? reportId);
    Task<WorkOrder?> GetForUpdateAsync(Guid workOrderId, Guid organizationId);
    Task<WorkOrder?> GetWithEventsAsync(Guid workOrderId, Guid organizationId);
    void Add(WorkOrder workOrder);
    void AddEvent(WorkOrderEvent workOrderEvent);
    Task SaveChangesAsync();
}
