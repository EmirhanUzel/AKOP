
using NetTopologySuite.Geometries;

namespace ReportService.Models;

public class Report
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string CitizenId { get; set; } = "";
    public string? Title { get; set; }
    public string Description { get; set; } = "";
    public string? CategoryCode { get; set; }
    public string? SubcategoryCode { get; set; }
    public double Latitude {get; set;}
    public double Longitude {get; set;}

    // Enlem/boylamın PostGIS karşılığı; yakınlık sorguları bu kolon üzerinden metreyle çalışır
    public Point Location { get; set; } = null!;
    public string? LocationDescription { get; set; }

    // Koordinattan sunucuda bulunur (ters geocoding); bulunamazsa null ve ihbar yönlendirilemez
    public string? City { get; set; }
    public string? District { get; set; }

    // Dinamik form cevapları; veritabanında jsonb, örnek: {"SIZE":"LARGE"}
    public string? Answers { get; set; }

    // Mükerrer: bu ihbar başka bir ihbara bağlandıysa o ana ihbarın Id'si; bağımsız ihbarda null
    public Guid? DuplicateOfReportId { get; set; }
    public Report? DuplicateOf { get; set; }
    public ReportStatus Status {get;set;} = ReportStatus.Pending;
    public DateTime CreatedAt {get;set;} = DateTime.UtcNow;
    public List<ReportImage> Images { get; set; } = new();




}