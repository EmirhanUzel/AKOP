using System.Security.Claims;

using Microsoft.AspNetCore.Mvc;

using ReportService.Clients;
using ReportService.Constants;
using ReportService.Services;

namespace ReportService.Controllers;

// Kurum uçlarının ortak adımı: giriş yapan kullanıcının kurumu InstitutionService'ten okunur (il istemciden alınmaz)
public static class CurrentOrganization
{
    public static async Task<(Reviewer? Reviewer, IActionResult? Error)> ResolveAsync(
        ControllerBase controller,
        IOrganizationClient organizationClient)
    {
        OrganizationInfo? organization;

        try
        {
            organization = await organizationClient.GetCurrentAsync(controller.Request.Headers.Authorization.ToString());
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return (null, controller.StatusCode(StatusCodes.Status503ServiceUnavailable, "Kurum bilgisi alınamadı."));
        }

        if (organization == null)
        {
            return (null, controller.Forbid());
        }

        // Birim hesabının birimi token'dan; birimi olmayan birim hesabı geçersiz sayılır
        Guid? departmentId = null;

        if (controller.User.IsInRole(RoleNames.DepartmentManager))
        {
            if (!Guid.TryParse(controller.User.FindFirstValue("departmentId"), out var parsed))
            {
                return (null, controller.Forbid());
            }

            departmentId = parsed;
        }

        var reviewer = new Reviewer(
            controller.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "",
            organization.Id,
            organization.City,
            organization.Name,
            departmentId);

        return (reviewer, null);
    }
}
