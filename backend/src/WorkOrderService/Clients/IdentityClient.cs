namespace WorkOrderService.Clients;

public class IdentityClient : IIdentityClient
{
    private readonly HttpClient _httpClient;

    public IdentityClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<FieldStaff>> GetFieldStaffAsync(string authorizationHeader)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/Users/my-institution/field-staff");
        request.Headers.TryAddWithoutValidation("Authorization", authorizationHeader);

        using var response = await _httpClient.SendAsync(request);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<List<FieldStaff>>() ?? new List<FieldStaff>();
    }
}
