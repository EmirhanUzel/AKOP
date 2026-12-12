namespace RoutingService.Clients;

public interface IReportClient
{
    // Kurum üstlenince ReportService ihbarı "Devam eden" yapar
    Task NotifyAcceptedAsync(Guid reportId, CancellationToken cancellationToken = default);
}
