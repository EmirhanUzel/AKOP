using RoutingService.DTOs;

namespace RoutingService.Services;

public interface IRouteService
{
    Task<RouteSummaryDto> RouteAsync(CreateRouteDto dto);
    Task<List<RouteSummaryDto>> GetSummariesAsync(IReadOnlyCollection<Guid> reportIds);
    Task<RouteSummaryDto> WithdrawAsync(Guid reportId);
    Task<RouteSummaryDto> RerouteAsync(Guid reportId, RerouteDto dto);
    Task<RouteSummaryDto> AssignAsync(Guid reportId, AssignRouteDto dto);
}
