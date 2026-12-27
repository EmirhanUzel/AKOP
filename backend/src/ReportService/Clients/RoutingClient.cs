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

        var result = new Dictionary<Guid, RoutingDto>();

        // Kimlikler adreste gider; uzun liste adres sınırını (8 KB) aşmasın diye 100'erli parçalar
        foreach (var chunk in reportIds.Distinct().Chunk(100))
        {
            var query = string.Join("&", chunk.Select(id => $"reportIds={id}"));
            var summaries = await _httpClient.GetFromJsonAsync<List<RouteSummary>>($"internal/routes?{query}");

            foreach (var summary in summaries ?? new List<RouteSummary>())
            {
                result[summary.ReportId] = summary.ToDto();
            }
        }

        return result;
    }

    // Kimlikler yalnızca yetki için okunur; RoutingDto'ya (vatandaşa dönen) eklenmez
    public async Task<Dictionary<Guid, RouteCandidates>> GetCandidatesAsync(IReadOnlyCollection<Guid> reportIds)
    {
        var result = new Dictionary<Guid, RouteCandidates>();

        foreach (var chunk in reportIds.Distinct().Chunk(100))
        {
            var query = string.Join("&", chunk.Select(id => $"reportIds={id}"));
            var summaries = await _httpClient.GetFromJsonAsync<List<RouteCandidateSummary>>($"internal/routes?{query}");

            foreach (var summary in summaries ?? new List<RouteCandidateSummary>())
            {
                result[summary.ReportId] = new RouteCandidates(
                    summary.Organizations
                        .Select(organization => new RouteCandidate(organization.OrganizationId, organization.DepartmentId, organization.Status))
                        .ToList(),
                    summary.AcceptedByOrganizationId,
                    summary.AcceptedByDepartmentId);
            }
        }

        return result;
    }

    public async Task<RoutingDto> AssignAsync(
        Guid reportId, Guid organizationId, string organizationName, Guid departmentId, string departmentName, string byUserId)
    {
        using var response = await _httpClient.PostAsJsonAsync($"internal/routes/{reportId}/assign", new
        {
            organizationId,
            organizationName,
            departmentId,
            departmentName,
            byUserId
        });

        switch (response.StatusCode)
        {
            case System.Net.HttpStatusCode.Conflict:
                throw new InvalidOperationException(await response.Content.ReadAsStringAsync());
            case System.Net.HttpStatusCode.BadRequest:
                throw new ArgumentException(await response.Content.ReadAsStringAsync());
        }

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<RouteSummary>())!.ToDto();
    }

    private class RouteCandidateSummary
    {
        public Guid ReportId { get; set; }
        public List<CandidateItem> Organizations { get; set; } = new();
        public Guid? AcceptedByOrganizationId { get; set; }
        public Guid? AcceptedByDepartmentId { get; set; }
    }

    private class CandidateItem
    {
        public Guid OrganizationId { get; set; }
        public Guid DepartmentId { get; set; }
        public string Status { get; set; } = "";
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
