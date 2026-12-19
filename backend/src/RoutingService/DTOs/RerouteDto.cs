using System.ComponentModel.DataAnnotations;

namespace RoutingService.DTOs;

// ReportService gönderir: kategori düzeltildiğinde ya da ihbar gruptan ayrıldığında güncel bilgilerle
public class RerouteDto
{
    [MaxLength(50)]
    public string? CategoryCode { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    [MaxLength(100)]
    public string? District { get; set; }

    // Kategori değiştiyse true: eski kategori için reddeden kurum yeni kategoriden de sorumluysa yeniden değerlendirir.
    // Gruptan ayırmada false: ret kararı olduğu gibi kalır
    public bool ReopenRejected { get; set; }

    // İşlemi yapan kurum kullanıcısı; karar kaydına yazılır
    [MaxLength(100)]
    public string ByUserId { get; set; } = "";
}
