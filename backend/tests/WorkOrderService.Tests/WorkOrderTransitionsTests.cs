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
    [InlineData(Created, false, false)]
    [InlineData(Assigned, true, false)]
    [InlineData(InProgress, false, true)]
    [InlineData(OnHold, false, true)]
    [InlineData(Completed, false, true)]
    [InlineData(Cancelled, false, false)]
    public void AssignedNeedsTeamOrPerson_FieldWorkNeedsPerson(WorkOrderStatus to, bool teamOrPerson, bool person)
    {
        Assert.Equal(teamOrPerson, WorkOrderTransitions.RequiresTeamOrPerson(to));
        Assert.Equal(person, WorkOrderTransitions.RequiresPerson(to));
    }
}
