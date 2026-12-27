namespace ReportService.DTOs;

public class ReportStatusDto
{
    public Guid ReportId { get; set; }

    // Pending, InProgress, Resolved
    public string Status { get; set; } = "";
}
