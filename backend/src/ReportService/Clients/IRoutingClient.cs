using ReportService.DTOs;

namespace ReportService.Clients;

public interface IRoutingClient
{
    // İhbarı sorumlu kurumlara önerir; RoutingService idempotent, aynı ihbar ikinci kez gelirse bir şey değişmez
    Task<RoutingDto> RouteAsync(Guid reportId, string? categoryCode, string? city, string? district);

    // İhbar elle birleştirildi: bekleyen adaylar geri çekilir. Bir kurum üstlendiyse InvalidOperationException (409)
    Task WithdrawAsync(Guid reportId);

    // Kategori düzeltildi ya da ihbar gruptan ayrıldı; sorumlular yeniden bulunur. Bir kurum üstlendiyse InvalidOperationException (409)
    Task<RoutingDto> RerouteAsync(
        Guid reportId, string? categoryCode, string? city, string? district, bool reopenRejected, string byUserId);

    // İhbar başına yönlendirme özeti, tek toplu istekte
    Task<Dictionary<Guid, RoutingDto>> GetSummariesAsync(IReadOnlyCollection<Guid> reportIds);

    // İhbarı üstlenen kurumun kimliği; kimse üstlenmediyse null
    Task<Guid?> GetAcceptedOrganizationIdAsync(Guid reportId);
}
