using Microsoft.EntityFrameworkCore;

using WorkOrderService.Data;
using WorkOrderService.Models;

namespace WorkOrderService.Repositories;

public class FieldTeamRepository : IFieldTeamRepository
{
    private readonly WorkOrderDbContext _dbContext;

    public FieldTeamRepository(WorkOrderDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<FieldTeam>> ListAsync(Guid organizationId, Guid? departmentId)
    {
        return await _dbContext.FieldTeams
            .AsNoTracking()
            .Include(team => team.Members)
            .Include(team => team.Skills)
            .Where(team => team.OrganizationId == organizationId && (departmentId == null || team.DepartmentId == departmentId))
            .OrderBy(team => team.Name)
            .ToListAsync();
    }

    public async Task<FieldTeam?> GetForUpdateAsync(Guid teamId, Guid organizationId)
    {
        return await _dbContext.FieldTeams
            .Include(team => team.Members)
            .Include(team => team.Skills)
            .FirstOrDefaultAsync(team => team.Id == teamId && team.OrganizationId == organizationId);
    }

    public async Task<TeamMember?> FindMemberAsync(Guid organizationId, string userId)
    {
        return await _dbContext.TeamMembers
            .Include(member => member.Team)
            .FirstOrDefaultAsync(member => member.OrganizationId == organizationId && member.UserId == userId);
    }

    public async Task<Dictionary<string, int>> CountOpenWorkOrdersAsync(Guid organizationId, IReadOnlyCollection<string> userIds)
    {
        return await _dbContext.WorkOrders
            .Where(workOrder => workOrder.OrganizationId == organizationId
                && workOrder.AssignedToUserId != null
                && userIds.Contains(workOrder.AssignedToUserId)
                && workOrder.Status != WorkOrderStatus.Completed
                && workOrder.Status != WorkOrderStatus.Cancelled)
            .GroupBy(workOrder => workOrder.AssignedToUserId!)
            .Select(group => new { UserId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.UserId, item => item.Count);
    }

    public async Task<Dictionary<Guid, (int Open, int Unassigned)>> CountOpenByTeamAsync(
        Guid organizationId, IReadOnlyCollection<Guid> teamIds)
    {
        var rows = await _dbContext.WorkOrders
            .Where(workOrder => workOrder.OrganizationId == organizationId
                && workOrder.AssignedTeamId != null
                && teamIds.Contains(workOrder.AssignedTeamId.Value)
                && workOrder.Status != WorkOrderStatus.Completed
                && workOrder.Status != WorkOrderStatus.Cancelled)
            .GroupBy(workOrder => workOrder.AssignedTeamId!.Value)
            .Select(group => new
            {
                TeamId = group.Key,
                Open = group.Count(),
                Unassigned = group.Count(workOrder => workOrder.AssignedToUserId == null)
            })
            .ToListAsync();

        return rows.ToDictionary(row => row.TeamId, row => (row.Open, row.Unassigned));
    }

    public async Task<List<StaffLeave>> GetLeavesAsync(Guid organizationId, IReadOnlyCollection<string> userIds, DateTime endsAfter)
    {
        return await _dbContext.StaffLeaves
            .AsNoTracking()
            .Where(leave => leave.OrganizationId == organizationId && userIds.Contains(leave.UserId) && leave.EndsAt > endsAfter)
            .OrderBy(leave => leave.StartsAt)
            .ToListAsync();
    }

    public async Task<StaffLeave?> GetLeaveForUpdateAsync(Guid leaveId, Guid organizationId)
    {
        return await _dbContext.StaffLeaves
            .FirstOrDefaultAsync(leave => leave.Id == leaveId && leave.OrganizationId == organizationId);
    }

    public void AddTeam(FieldTeam team) => _dbContext.FieldTeams.Add(team);
    public void AddMember(TeamMember member) => _dbContext.TeamMembers.Add(member);
    public void RemoveMember(TeamMember member) => _dbContext.TeamMembers.Remove(member);
    public void AddLeave(StaffLeave leave) => _dbContext.StaffLeaves.Add(leave);
    public void RemoveLeave(StaffLeave leave) => _dbContext.StaffLeaves.Remove(leave);
    public Task SaveChangesAsync() => _dbContext.SaveChangesAsync();
}
