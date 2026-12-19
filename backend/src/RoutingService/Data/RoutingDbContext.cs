using Microsoft.EntityFrameworkCore;

using RoutingService.Models;

namespace RoutingService.Data;

public class RoutingDbContext : DbContext
{
    public RoutingDbContext(DbContextOptions<RoutingDbContext> options)
        : base(options)
    {
    }

    public DbSet<ReportCandidate> ReportCandidates { get; set; } = null!;

    public DbSet<RoutingDecision> RoutingDecisions { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ReportCandidate>(entity =>
        {
            entity.HasKey(candidate => candidate.Id);

            entity.Property(candidate => candidate.OrganizationName)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(candidate => candidate.DepartmentName)
                .IsRequired()
                .HasMaxLength(200);

            // Metin olarak: kısmi indeksin filtresi okunur kalsın
            entity.Property(candidate => candidate.Status)
                .HasConversion<string>()
                .HasMaxLength(20);

            // Aynı ihbar aynı kuruma iki kez önerilmez (yönlendirme ikinci kez gelirse)
            entity.HasIndex(candidate => new { candidate.ReportId, candidate.OrganizationId })
                .IsUnique();

            // Bir ihbarda yalnızca bir kurum üstlenebilir; aynı anda iki "Üstlen" gelirse ikincisi burada düşer
            entity.HasIndex(candidate => candidate.ReportId)
                .HasDatabaseName("IX_ReportCandidates_ReportId_Accepted")
                .IsUnique()
                .HasFilter("\"Status\" = 'Accepted'");

            entity.HasIndex(candidate => new { candidate.OrganizationId, candidate.ProposedAt });
        });

        modelBuilder.Entity<RoutingDecision>(entity =>
        {
            entity.HasKey(decision => decision.Id);

            entity.Property(decision => decision.Decision)
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(decision => decision.RejectReason)
                .HasMaxLength(1000);

            entity.Property(decision => decision.Note)
                .HasMaxLength(300);

            entity.Property(decision => decision.DecidedByUserId)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasOne(decision => decision.Candidate)
                .WithMany(candidate => candidate.Decisions)
                .HasForeignKey(decision => decision.CandidateId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
