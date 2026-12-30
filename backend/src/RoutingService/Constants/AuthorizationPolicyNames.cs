namespace RoutingService.Constants;

public static class AuthorizationPolicyNames
{
    public const string OrganizationMemberOnly = "OrganizationMemberOnly";
    public const string OrganizationManagerOnly = "OrganizationManagerOnly";

    // Birim hesabı: üstlenir, reddeder (yalnızca kendi birimindeki aday)
    public const string DepartmentManagerOnly = "DepartmentManagerOnly";
}
