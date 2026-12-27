namespace WorkOrderService.Constants;

public static class AuthorizationPolicyNames
{
    // İş emirlerini görebilen kurum hesapları: kurum yöneticisi (kurumun tamamı), birim (kendi birimi), saha personeli (kendine atanan)
    public const string WorkOrderReader = "WorkOrderReader";

    // İş emri üzerinde işlem yapanlar: birim ve saha personeli
    public const string WorkOrderWorker = "WorkOrderWorker";

    // İş emri açan ve personel atayan: yalnızca birim hesabı
    public const string DepartmentManagerOnly = "DepartmentManagerOnly";
}
