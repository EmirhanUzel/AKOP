namespace WorkOrderService.Clients;

public interface IReportClient
{
    // İş emri tamamlandı: ihbar (grubuyla) "Çözüldü" olur. Zaten çözüldüyse bir şey değişmez.
    // İhbar artık bu birimde değilse ya da çözülemiyorsa InvalidOperationException (409)
    Task ResolveAsync(Guid reportId, Guid organizationId, Guid departmentId);
}
