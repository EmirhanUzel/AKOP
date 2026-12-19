namespace RoutingService.Models;

// Kurumun aday üzerindeki kararı; kim, ne zaman, neden
public class RoutingDecision
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CandidateId { get; set; }
    public ReportCandidate Candidate { get; set; } = null!;

    public DecisionType Decision { get; set; }

    // Yalnızca retlerde; vatandaşa dönmez (kurum personelinin serbest metni)
    public string? RejectReason { get; set; }

    // Yeniden yönlendirme ve birim değişikliğinde ne değişti, örnek: "Fen İşleri Müdürlüğü → Temizlik İşleri Müdürlüğü"
    public string? Note { get; set; }

    public string DecidedByUserId { get; set; } = "";
    public DateTime DecidedAt { get; set; } = DateTime.UtcNow;
}
