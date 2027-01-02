namespace WorkOrderService.Clients;

public class InstitutionClient : IInstitutionClient
{
    private readonly HttpClient _httpClient;

    public InstitutionClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<DepartmentInfo>> GetOwnDepartmentsAsync(string authorizationHeader)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/Organizations/me/departments");
        request.Headers.TryAddWithoutValidation("Authorization", authorizationHeader);

        using var response = await _httpClient.SendAsync(request);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<List<DepartmentInfo>>() ?? new List<DepartmentInfo>();
    }
}
