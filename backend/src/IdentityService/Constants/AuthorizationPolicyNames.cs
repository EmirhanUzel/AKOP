namespace IdentityService.Constants;
public static class AuthorizationPolicyNames
{
    public const string SystemAdminOnly = "SystemAdminOnly";
    public const string OrgManagerOnly = "OrgManagerOnly";

    // Kurum yöneticisi ve birim hesabı: kurumun personelini görür (iş emrine atamak için)
    public const string OrganizationStaffReader = "OrganizationStaffReader";

}
