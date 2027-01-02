namespace WorkOrderService.Models;

// Saha personelinin iş emri görünürlüğü: kendisine atananlar ve ekibine gelip henüz kimseye verilmemiş olanlar.
// Ekip sorumlusu ekibinin bütün işlerini görür. Ekipte değilse yalnızca kendisine atananlar
public record FieldStaffScope(string UserId, Guid? TeamId, bool IsLeader)
{
    public bool CanSee(WorkOrder workOrder) =>
        workOrder.AssignedToUserId == UserId
        || (TeamId != null && workOrder.AssignedTeamId == TeamId && (IsLeader || workOrder.AssignedToUserId == null));
}
