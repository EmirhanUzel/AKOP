using ReportService.DTOs;

namespace ReportService.Clients;

public class RoutingClient : IRoutingClient
{
    private readonly HttpClient _httpClient;

    public RoutingClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<RoutingDto> RouteAsync(Guid reportId, string? categoryCode, string? city, string? district)
    {
        using var response = await _httpClient.PostAsJsonAsync("internal/routes", new
        {
            reportId,
            categoryCode,
            city,
            district
        });

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<RouteSummary>())!.ToDto();
    }

    public async Task<RoutingDto> RerouteAsync(
        Guid reportId, string? categoryCode, string? city, string? district, bool reopenRejected, string byUserId)
    {
        using var response = await _httpClient.PostAsJsonAsync($"internal/routes/{reportId}/reroute", new
        {
            categoryCode,
            city,
            district,
            reopenRejected,
            byUserId
        });

        if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
        {
            throw new InvalidOperationException(await response.Content.ReadAsStringAsync());
        }

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<RouteSummary>())!.ToDto();
    }

    public async Task WithdrawAsync(Guid reportId)
    {
        using var response = await _httpClient.PostAsync($"internal/routes/{reportId}/withdraw", null);

        if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
        {
            throw new InvalidOperationException(await response.Content.ReadAsStringAsync());
        }

        response.EnsureSuccessStatusCode();
    }

    public async Task<Dictionary<Guid, RoutingDto>> GetSummariesAsync(IReadOnlyCollection<Guid> reportIds)
    {
        if (reportIds.Count == 0)
        {
            return new Dictionary<Guid, RoutingDto>();
        }

        var query = string.Join("&", reportIds.Select(id => $"reportIds={id}"));
        var summaries = await _httpClient.GetFromJsonAsync<List<RouteSummary>>($"internal/routes?{query}");

        return (summaries ?? new List<RouteSummary>())
            .ToDictionary(summary => summary.ReportId, summary => summary.ToDto());
    }

    private class RouteSummary : RoutingDto
    {
        public Guid ReportId { get; set; }

        public RoutingDto ToDto()
        {
            return new RoutingDto
            {
                State = State,
                Organizations = Organizations,
                AcceptedBy = AcceptedBy
            };
        }
    }
}
