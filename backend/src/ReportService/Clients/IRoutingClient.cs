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

    // İhbarların aday kurum ve birimleri (kimlikleriyle), yetki kontrolü ve birim süzgeci için. Vatandaşa iletilmez
    Task<Dictionary<Guid, RouteCandidates>> GetCandidatesAsync(IReadOnlyCollection<Guid> reportIds);

    // Karar A: kurum ihbarı bir birimine atar. Başka kurum üstlendiyse InvalidOperationException (409),
    // ihbar zaten o birimdeyse ArgumentException (400)
    Task<RoutingDto> AssignAsync(
        Guid reportId, Guid organizationId, string organizationName, Guid departmentId, string departmentName, string byUserId);
}
