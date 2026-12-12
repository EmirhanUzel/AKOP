using ReportService.DTOs;

namespace ReportService.Clients;

public interface IRoutingClient
{
    // İhbarı sorumlu kurumlara önerir; RoutingService idempotent, aynı ihbar ikinci kez gelirse bir şey değişmez
    Task<RoutingDto> RouteAsync(Guid reportId, string? categoryCode, string? city, string? district);

    // İhbar başına yönlendirme özeti, tek toplu istekte
    Task<Dictionary<Guid, RoutingDto>> GetSummariesAsync(IReadOnlyCollection<Guid> reportIds);
}
