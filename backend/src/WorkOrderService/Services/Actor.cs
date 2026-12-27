using System.Security.Claims;

using WorkOrderService.Constants;

namespace WorkOrderService.Services;

// İsteği yapan kurum kullanıcısı; kurum ve birim token'dan gelir, istemciden alınmaz
public record Actor(string UserId, string Role, Guid OrganizationId, Guid? DepartmentId)
{
    public bool IsDepartment => Role == RoleNames.DepartmentManager && DepartmentId != null;
    public bool IsFieldStaff => Role == RoleNames.FieldStaff;
    public bool IsOrganizationManager => Role == RoleNames.OrgManager;

    public static Actor? From(ClaimsPrincipal user)
    {
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var role = user.FindFirstValue(ClaimTypes.Role);

        if (userId == null || role == null || !Guid.TryParse(user.FindFirstValue("institutionId"), out var organizationId))
        {
            return null;
        }

        Guid? departmentId = Guid.TryParse(user.FindFirstValue("departmentId"), out var parsed) ? parsed : null;

        // Birim hesabının birimi yoksa token bozuk sayılır
        if (role == RoleNames.DepartmentManager && departmentId == null)
        {
            return null;
        }

        return new Actor(userId, role, organizationId, departmentId);
    }
}
