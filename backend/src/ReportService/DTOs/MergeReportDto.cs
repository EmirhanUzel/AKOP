using System.ComponentModel.DataAnnotations;

namespace ReportService.DTOs;

public class MergeReportDto
{
    // Bu ihbarın grubuna bağlanılır; bağlı bir ihbar verilirse onun ana ihbarı kullanılır
    [Required]
    public Guid TargetReportId { get; set; }
}

public class ReportGroupDto
{
    // İşlemden sonra ihbarın bağlı olduğu ana ihbar (ayrılınca kendisi)
    public Guid RootReportId { get; set; }

    // Gruptaki toplam ihbar, ana ihbar dahil
    public int ReportCount { get; set; }
}
