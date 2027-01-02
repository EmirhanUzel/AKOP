namespace WorkOrderService.Models;

// İş emri durum geçişleri tek yerde. Servis başka bir geçişe izin vermez (409)
//
//   Created ──► Assigned ──► InProgress ──► Completed
//      │          │  ▲           │  ▲
//      │          │  └─ (geri) ──┘  │
//      │          │            OnHold
//      └──────────┴──────► Cancelled (Completed hariç her açık durumdan)
public static class WorkOrderTransitions
{
    private static readonly Dictionary<WorkOrderStatus, WorkOrderStatus[]> Allowed = new()
    {
        [WorkOrderStatus.Created] = new[] { WorkOrderStatus.Assigned, WorkOrderStatus.Cancelled },
        [WorkOrderStatus.Assigned] = new[] { WorkOrderStatus.InProgress, WorkOrderStatus.Created, WorkOrderStatus.Cancelled },
        [WorkOrderStatus.InProgress] = new[] { WorkOrderStatus.OnHold, WorkOrderStatus.Completed, WorkOrderStatus.Assigned, WorkOrderStatus.Cancelled },
        [WorkOrderStatus.OnHold] = new[] { WorkOrderStatus.InProgress, WorkOrderStatus.Cancelled },
        [WorkOrderStatus.Completed] = Array.Empty<WorkOrderStatus>(),
        [WorkOrderStatus.Cancelled] = Array.Empty<WorkOrderStatus>()
    };

    public static IReadOnlyList<WorkOrderStatus> From(WorkOrderStatus status) => Allowed[status];

    public static bool CanMove(WorkOrderStatus from, WorkOrderStatus to) => Allowed[from].Contains(to);

    public static bool IsClosed(WorkOrderStatus status) => status is WorkOrderStatus.Completed or WorkOrderStatus.Cancelled;

    // Bekletme ve iptalde neden zorunlu: geçmişe bakan neden durduğunu görebilmeli
    public static bool RequiresNote(WorkOrderStatus to) => to is WorkOrderStatus.OnHold or WorkOrderStatus.Cancelled;

    // "Atandı" için ekip ya da kişi yeter (ekibe atanan işi ekip sorumlusu bir üyeye verir)
    public static bool RequiresTeamOrPerson(WorkOrderStatus to) => to is WorkOrderStatus.Assigned;

    // Sahaya kişi çıkar: başlamak, bekletmek ve tamamlamak için işin bir kişide olması gerekir
    public static bool RequiresPerson(WorkOrderStatus to) =>
        to is WorkOrderStatus.InProgress or WorkOrderStatus.OnHold or WorkOrderStatus.Completed;
}
