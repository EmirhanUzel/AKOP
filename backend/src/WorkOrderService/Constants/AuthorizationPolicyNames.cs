namespace WorkOrderService.Constants;

public static class AuthorizationPolicyNames
{
    // İş emirlerini görebilen kurum hesapları: kurum yöneticisi (kurumun tamamı), birim (kendi birimi), saha personeli (kendine atanan)
    public const string WorkOrderReader = "WorkOrderReader";

    // İş emri üzerinde işlem yapanlar: birim ve saha personeli
    public const string WorkOrderWorker = "WorkOrderWorker";

    // Saha personeli: kendi ekibi (mobil)
    public const string FieldStaffOnly = "FieldStaffOnly";

    // Ekipleri görenler: kurum yöneticisi (kurumun tamamı) ve birim (kendi birimi)
    public const string TeamReader = "TeamReader";

    // İş emri açan ve personel atayan: yalnızca birim hesabı
    public const string DepartmentManagerOnly = "DepartmentManagerOnly";
}
