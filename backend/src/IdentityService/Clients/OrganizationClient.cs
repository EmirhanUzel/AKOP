using System.Net;
using System.Net.Http.Json;

namespace IdentityService.Clients;

public class OrganizationClient : IOrganizationClient
{
    private readonly HttpClient _httpClient;

    public OrganizationClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public Task<bool> ExistsAsync(
        Guid institutionId,
        string authorizationHeader,
        CancellationToken cancellationToken = default)
    {
        return SendExistsRequestAsync(
            $"api/organizations/{institutionId}",
            authorizationHeader,
            cancellationToken
        );
    }

    public Task<bool> CurrentOrganizationExistsAsync(
        string authorizationHeader,
        CancellationToken cancellationToken = default)
    {
        return SendExistsRequestAsync(
            "api/organizations/me",
            authorizationHeader,
            cancellationToken
        );
    }

    public async Task<bool> OwnDepartmentExistsAsync(
        Guid departmentId,
        string authorizationHeader,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/organizations/me/departments");
        request.Headers.TryAddWithoutValidation(
            "Authorization",
            authorizationHeader
        );

        using var response = await _httpClient.SendAsync(
            request,
            cancellationToken
        );

        response.EnsureSuccessStatusCode();

        var departments = await response.Content.ReadFromJsonAsync<List<DepartmentItem>>(cancellationToken)
            ?? new List<DepartmentItem>();

        return departments.Any(department => department.Id == departmentId);
    }

    private record DepartmentItem(Guid Id);

    private async Task<bool> SendExistsRequestAsync(
        string requestUri,
        string authorizationHeader,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.TryAddWithoutValidation(
            "Authorization",
            authorizationHeader
        );

        using var response = await _httpClient.SendAsync(
            request,
            cancellationToken
        );

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        response.EnsureSuccessStatusCode();
        return true;
    }
}
