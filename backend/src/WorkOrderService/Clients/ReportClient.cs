using System.Net;

namespace WorkOrderService.Clients;

public class ReportClient : IReportClient
{
    private readonly HttpClient _httpClient;

    public ReportClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task ResolveAsync(Guid reportId, Guid organizationId, Guid departmentId)
    {
        using var response = await _httpClient.PostAsJsonAsync($"internal/reports/{reportId}/resolved", new
        {
            organizationId,
            departmentId
        });

        // İhbarın durumu iş emrini tamamlamaya izin vermiyor (başka birime aktarıldı, bulunamadı...): kullanıcıya nedeni döner
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Conflict
            or HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
        {
            var reason = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"İhbar çözülemedi: {reason}");
        }

        response.EnsureSuccessStatusCode();
    }
}
