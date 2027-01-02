using WorkOrderService.Models;

namespace WorkOrderService.Repositories;

public interface IWorkOrderRepository
{
    Task<bool> HasOpenForReportAsync(Guid reportId);
    // fieldStaff verilirse saha personelinin görebildikleri (FieldStaffScope)
    Task<List<WorkOrder>> ListAsync(Guid organizationId, Guid? departmentId, FieldStaffScope? fieldStaff, WorkOrderStatus? status, Guid? reportId);
    Task<WorkOrder?> GetForUpdateAsync(Guid workOrderId, Guid organizationId);
    Task<WorkOrder?> GetWithEventsAsync(Guid workOrderId, Guid organizationId);
    void Add(WorkOrder workOrder);
    void AddEvent(WorkOrderEvent workOrderEvent);
    Task SaveChangesAsync();
}
