namespace WorkOrderService.Clients;

public class RoutingClient : IRoutingClient
{
    private readonly HttpClient _httpClient;

    public RoutingClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<AcceptedBy> GetAcceptedByAsync(Guid reportId)
    {
        var summaries = await _httpClient.GetFromJsonAsync<List<RouteSummary>>($"internal/routes?reportIds={reportId}");
        var summary = summaries?.FirstOrDefault(item => item.ReportId == reportId);

        return new AcceptedBy(summary?.AcceptedByOrganizationId, summary?.AcceptedByDepartmentId);
    }

    private class RouteSummary
    {
        public Guid ReportId { get; set; }
        public Guid? AcceptedByOrganizationId { get; set; }
        public Guid? AcceptedByDepartmentId { get; set; }
    }
}
