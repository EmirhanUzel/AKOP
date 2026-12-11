namespace RoutingService.Clients;

public class InstitutionClient : IInstitutionClient
{
    private readonly HttpClient _httpClient;

    public InstitutionClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<ResponsibleOrganization>> GetResponsibleAsync(
        string categoryCode,
        string city,
        string? district,
        CancellationToken cancellationToken = default)
    {
        var query = $"category={Uri.EscapeDataString(categoryCode)}&city={Uri.EscapeDataString(city)}";

        if (!string.IsNullOrWhiteSpace(district))
        {
            query += $"&district={Uri.EscapeDataString(district)}";
        }

        var result = await _httpClient.GetFromJsonAsync<List<ResponsibleOrganization>>(
            $"api/Organizations/responsible?{query}",
            cancellationToken);

        return result ?? new List<ResponsibleOrganization>();
    }
}
