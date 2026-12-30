namespace ReportService.Constants;

public static class AuthorizationPolicyNames
{
    public const string CitizenOnly = "CitizenOnly";
    public const string OrganizationMemberOnly = "OrganizationMemberOnly";
    public const string OrganizationManagerOnly = "OrganizationManagerOnly";

    // Birim hesabı: ihbar üzerindeki işlemler (yalnızca kendi birimindeki ihbar)
    public const string DepartmentManagerOnly = "DepartmentManagerOnly";
}
