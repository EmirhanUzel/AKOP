using WorkOrderService.Models;

using static WorkOrderService.Models.WorkOrderStatus;

namespace WorkOrderService.Tests;

public class WorkOrderTransitionsTests
{
    [Theory]
    [InlineData(Created, Assigned)]
    [InlineData(Created, Cancelled)]
    [InlineData(Assigned, InProgress)]
    [InlineData(Assigned, Created)]
    [InlineData(InProgress, OnHold)]
    [InlineData(InProgress, Completed)]
    [InlineData(InProgress, Assigned)]
    [InlineData(OnHold, InProgress)]
    [InlineData(OnHold, Cancelled)]
    public void Allowed(WorkOrderStatus from, WorkOrderStatus to)
    {
        Assert.True(WorkOrderTransitions.CanMove(from, to));
    }

    [Theory]
    [InlineData(Created, InProgress)]
    [InlineData(Created, Completed)]
    [InlineData(Assigned, Completed)]
    [InlineData(OnHold, Completed)]
    [InlineData(Completed, InProgress)]
    [InlineData(Completed, Cancelled)]
    [InlineData(Cancelled, Created)]
    [InlineData(InProgress, InProgress)]
    public void NotAllowed(WorkOrderStatus from, WorkOrderStatus to)
    {
        Assert.False(WorkOrderTransitions.CanMove(from, to));
    }

    [Fact]
    public void EveryStatusHasARule_AndClosedStatusesAreFinal()
    {
        foreach (var status in Enum.GetValues<WorkOrderStatus>())
        {
            var next = WorkOrderTransitions.From(status);

            Assert.Equal(WorkOrderTransitions.IsClosed(status), next.Count == 0);
        }
    }

    [Fact]
    public void EveryOpenStatusCanBeCancelled_ExceptCompleted()
    {
        foreach (var status in Enum.GetValues<WorkOrderStatus>().Where(status => !WorkOrderTransitions.IsClosed(status)))
        {
            Assert.True(WorkOrderTransitions.CanMove(status, Cancelled), status.ToString());
        }
    }

    [Theory]
    [InlineData(OnHold, true)]
    [InlineData(Cancelled, true)]
    [InlineData(InProgress, false)]
    [InlineData(Completed, false)]
    public void NoteIsRequiredForHoldAndCancel(WorkOrderStatus to, bool required)
    {
        Assert.Equal(required, WorkOrderTransitions.RequiresNote(to));
    }

    [Theory]
    [InlineData(Created, false)]
    [InlineData(Assigned, true)]
    [InlineData(InProgress, true)]
    [InlineData(Completed, true)]
    [InlineData(Cancelled, false)]
    public void AssigneeIsRequiredOnceWorkIsHandedOver(WorkOrderStatus to, bool required)
    {
        Assert.Equal(required, WorkOrderTransitions.RequiresAssignee(to));
    }
}
