using System.Net;

namespace ReportService.Clients;

public class OrganizationClient : IOrganizationClient
{
    private readonly HttpClient _httpClient;

    public OrganizationClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<OrganizationInfo?> GetCurrentAsync(string authorizationHeader)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/Organizations/me");
        request.Headers.TryAddWithoutValidation("Authorization", authorizationHeader);

        using var response = await _httpClient.SendAsync(request);

        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<OrganizationInfo>();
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
