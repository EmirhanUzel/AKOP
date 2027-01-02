namespace WorkOrderService.Models;

// Ekibin uzmanlık alanı: ReportService'teki ihbar kategorisi kodu. Birimin kategorilerinden seçilir.
// İleride "bu ihbara hangi ekip uygun" (akıllı ekip önerisi) bu eşleşmeden başlar
public class TeamSkill
{
    public Guid TeamId { get; set; }
    public FieldTeam Team { get; set; } = null!;

    public string CategoryCode { get; set; } = "";
}
