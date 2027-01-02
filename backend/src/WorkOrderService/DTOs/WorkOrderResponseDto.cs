namespace WorkOrderService.DTOs;

public class WorkOrderResponseDto
{
    public Guid Id { get; set; }
    public Guid ReportId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid DepartmentId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string Status { get; set; } = "";
    public string? AssignedToUserId { get; set; }
    public string? AssignedToName { get; set; }

    // Atanan kişinin ekibi (GET /api/Teams/{id}); ekipte değilse null
    public Guid? AssignedTeamId { get; set; }
    public DateTime? DueAt { get; set; }

    // Planlanan bitiş geçti ve iş hâlâ açık
    public bool IsOverdue { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    // Bu durumdan geçilebilecek durumlar; panel düğmeleri buna göre gösterir
    public List<string> NextStatuses { get; set; } = new();

    // Yalnızca detayda dolu; listede boş
    public List<WorkOrderEventDto> Events { get; set; } = new();
}

public class WorkOrderEventDto
{
    public Guid Id { get; set; }
    public string Type { get; set; } = "";
    public string? FromStatus { get; set; }
    public string? ToStatus { get; set; }
    public string? Note { get; set; }
    public string ByUserId { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
