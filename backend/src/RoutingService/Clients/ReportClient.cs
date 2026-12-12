namespace RoutingService.Clients;

public class ReportClient : IReportClient
{
    private readonly HttpClient _httpClient;

    public ReportClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task NotifyAcceptedAsync(Guid reportId, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsync($"internal/reports/{reportId}/accepted", null, cancellationToken);

        response.EnsureSuccessStatusCode();
    }
}
