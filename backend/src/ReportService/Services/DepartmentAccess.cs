using ReportService.Clients;

namespace ReportService.Services;

// Birim yetkisi: ihbar üzerindeki işlemleri (birleştirme, ayırma, kategori, ek bilgi, çözme) ihbarın birimi yapar.
// Birim, ihbarın RoutingService'teki adayıdır; kurum yöneticisi yalnızca dağıtır (karar A)
public static class DepartmentAccess
{
    // Birim ihbarda söz sahibi mi (önerildi ya da üstlendi). Değilse ihbar ona "bulunamadı" sayılır
    public static async Task EnsureActiveAsync(IRoutingClient routingClient, Guid rootReportId, Reviewer reviewer)
    {
        if (!reviewer.IsDepartment)
        {
            throw new UnauthorizedAccessException("Bu işlemi ihbarın birimi yapar; kurum hesabı ihbarı birime yönlendirir.");
        }

        var candidates = (await routingClient.GetCandidatesAsync(new[] { rootReportId }))
            .GetValueOrDefault(rootReportId, RouteCandidates.None);

        if (!candidates.IsActiveFor(reviewer.OrganizationId, reviewer.DepartmentId!.Value))
        {
            throw new KeyNotFoundException("İhbar bulunamadı.");
        }
    }

    // Yalnızca ihbarı üstlenen birim
    public static async Task EnsureAcceptedByAsync(IRoutingClient routingClient, Guid rootReportId, Reviewer reviewer)
    {
        if (!reviewer.IsDepartment)
        {
            throw new UnauthorizedAccessException("İhbarı yalnızca üstlenen birim çözebilir.");
        }

        var candidates = (await routingClient.GetCandidatesAsync(new[] { rootReportId }))
            .GetValueOrDefault(rootReportId, RouteCandidates.None);

        if (candidates.AcceptedByOrganizationId != reviewer.OrganizationId
            || candidates.AcceptedByDepartmentId != reviewer.DepartmentId)
        {
            throw new UnauthorizedAccessException("İhbarı yalnızca üstlenen birim çözebilir.");
        }
    }
}
