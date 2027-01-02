namespace ReportService.Clients;

public class WorkOrderClient : IWorkOrderClient
{
    private readonly HttpClient _httpClient;

    public WorkOrderClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<bool> IsAssignedAsync(Guid reportId, Guid organizationId, string userId)
    {
        var result = await _httpClient.GetFromJsonAsync<AssignedResult>(
            $"internal/work-orders/assigned?reportId={reportId}&organizationId={organizationId}&userId={Uri.EscapeDataString(userId)}");

        return result?.Assigned == true;
    }

    private record AssignedResult(bool Assigned);
}
