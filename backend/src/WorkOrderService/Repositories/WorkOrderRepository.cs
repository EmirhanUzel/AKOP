using Microsoft.EntityFrameworkCore;

using WorkOrderService.Data;
using WorkOrderService.Models;

namespace WorkOrderService.Repositories;

public class WorkOrderRepository : IWorkOrderRepository
{
    private readonly WorkOrderDbContext _dbContext;

    public WorkOrderRepository(WorkOrderDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<bool> HasOpenForReportAsync(Guid reportId)
    {
        return await _dbContext.WorkOrders.AnyAsync(workOrder =>
            workOrder.ReportId == reportId &&
            workOrder.Status != WorkOrderStatus.Completed &&
            workOrder.Status != WorkOrderStatus.Cancelled);
    }

    public async Task<bool> IsAssignedAsync(Guid reportId, Guid organizationId, string userId)
    {
        return await _dbContext.WorkOrders.AnyAsync(workOrder =>
            workOrder.ReportId == reportId &&
            workOrder.OrganizationId == organizationId &&
            workOrder.AssignedToUserId == userId);
    }

    // Kurum her zaman süzülür; birim ve atanan kişi verilirse onlar da
    public async Task<List<WorkOrder>> ListAsync(
        Guid organizationId, Guid? departmentId, string? assignedToUserId, WorkOrderStatus? status, Guid? reportId)
    {
        var query = _dbContext.WorkOrders
            .AsNoTracking()
            .Where(workOrder => workOrder.OrganizationId == organizationId);

        if (departmentId != null)
        {
            query = query.Where(workOrder => workOrder.DepartmentId == departmentId);
        }

        if (assignedToUserId != null)
        {
            query = query.Where(workOrder => workOrder.AssignedToUserId == assignedToUserId);
        }

        if (status != null)
        {
            query = query.Where(workOrder => workOrder.Status == status);
        }

        if (reportId != null)
        {
            query = query.Where(workOrder => workOrder.ReportId == reportId);
        }

        return await query
            .OrderByDescending(workOrder => workOrder.UpdatedAt)
            .ToListAsync();
    }

    // Başka kurumun iş emri null döner; varlığı sızmasın
    public async Task<WorkOrder?> GetForUpdateAsync(Guid workOrderId, Guid organizationId)
    {
        return await _dbContext.WorkOrders
            .FirstOrDefaultAsync(workOrder => workOrder.Id == workOrderId && workOrder.OrganizationId == organizationId);
    }

    public async Task<WorkOrder?> GetWithEventsAsync(Guid workOrderId, Guid organizationId)
    {
        return await _dbContext.WorkOrders
            .AsNoTracking()
            .Include(workOrder => workOrder.Events)
            .FirstOrDefaultAsync(workOrder => workOrder.Id == workOrderId && workOrder.OrganizationId == organizationId);
    }

    public void Add(WorkOrder workOrder)
    {
        _dbContext.WorkOrders.Add(workOrder);
    }

    public void AddEvent(WorkOrderEvent workOrderEvent)
    {
        _dbContext.WorkOrderEvents.Add(workOrderEvent);
    }

    public async Task SaveChangesAsync()
    {
        await _dbContext.SaveChangesAsync();
    }
}
