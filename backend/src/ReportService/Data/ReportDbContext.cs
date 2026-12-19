using Microsoft.EntityFrameworkCore;

using ReportService.Constants;
using ReportService.Models;

namespace ReportService.Data;

public class ReportDbContext : DbContext
{
    public ReportDbContext(DbContextOptions<ReportDbContext> options)
        : base(options)
    {
    }

    public DbSet<Report> Reports { get; set; } = null!;

    public DbSet<ReportImage> ReportImages { get; set; } = null!;

    public DbSet<ReportLinkEvent> ReportLinkEvents { get; set; } = null!;

    public DbSet<ReportInfoRequest> ReportInfoRequests { get; set; } = null!;

    public DbSet<ReportCategoryChange> ReportCategoryChanges { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasPostgresExtension("postgis");

        modelBuilder.Entity<Report>(entity =>
        {
            entity.HasKey(report => report.Id);

            entity.Property(report => report.CitizenId)
                .IsRequired()
                .HasMaxLength(450);

            entity.Property(report => report.Title)
                .HasMaxLength(120);

            entity.Property(report => report.Description)
                .IsRequired()
                .HasMaxLength(2000);

            entity.Property(report => report.CategoryCode)
                .HasMaxLength(50);

            entity.Property(report => report.SubcategoryCode)
                .HasMaxLength(50);

            entity.Property(report => report.LocationDescription)
                .HasMaxLength(300);

            entity.Property(report => report.City)
                .HasMaxLength(100);

            entity.Property(report => report.District)
                .HasMaxLength(100);

            entity.Property(report => report.Answers)
                .HasColumnType("jsonb");

            // geography: mesafeler derece yerine metre olarak hesaplanır
            entity.Property(report => report.Location)
                .IsRequired()
                .HasColumnType("geography (point, 4326)");

            entity.HasIndex(report => report.Location)
                .HasMethod("gist");

            // Bağlı ihbar her zaman ana ihbarı gösterir; ana ihbar silinse bile bağlı ihbarlar silinmez
            entity.HasOne(report => report.DuplicateOf)
                .WithMany()
                .HasForeignKey(report => report.DuplicateOfReportId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(report => report.DuplicateOfReportId);

            entity.Property(report => report.Status)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(report => report.CreatedAt)
                .IsRequired();

            entity.HasIndex(report => new
            {
                report.CitizenId,
                report.CreatedAt
            });
        });

        modelBuilder.Entity<ReportImage>(entity =>
        {
            entity.HasKey(image => image.Id);

            entity.Property(image => image.StorageKey)
                .IsRequired()
                .HasMaxLength(300);

            entity.Property(image => image.ContentType)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(image => image.CreatedAt)
                .IsRequired();

            entity.HasIndex(image => image.StorageKey)
                .IsUnique();

            entity.HasOne(image => image.Report)
                .WithMany(report => report.Images)
                .HasForeignKey(image => image.ReportId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ReportLinkEvent>(entity =>
        {
            entity.HasKey(linkEvent => linkEvent.Id);

            entity.Property(linkEvent => linkEvent.Action)
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(linkEvent => linkEvent.ByUserId)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasIndex(linkEvent => linkEvent.ReportId);
        });

        modelBuilder.Entity<ReportCategoryChange>(entity =>
        {
            entity.HasKey(change => change.Id);
            entity.Property(change => change.FromCategoryCode).HasMaxLength(50);
            entity.Property(change => change.FromSubcategoryCode).HasMaxLength(50);
            entity.Property(change => change.ToCategoryCode).IsRequired().HasMaxLength(50);
            entity.Property(change => change.ToSubcategoryCode).HasMaxLength(50);
            entity.Property(change => change.ByUserId).IsRequired().HasMaxLength(100);
            entity.HasIndex(change => change.ReportId);
        });

        modelBuilder.Entity<ReportInfoRequest>(entity =>
        {
            entity.HasKey(infoRequest => infoRequest.Id);

            entity.Property(infoRequest => infoRequest.Question)
                .IsRequired()
                .HasMaxLength(InfoRequestLimits.QuestionMaxLength);

            entity.Property(infoRequest => infoRequest.Answer)
                .HasMaxLength(InfoRequestLimits.AnswerMaxLength);

            entity.Property(infoRequest => infoRequest.RequestedByUserId)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(infoRequest => infoRequest.OrganizationName)
                .IsRequired()
                .HasMaxLength(200);

            entity.HasIndex(infoRequest => infoRequest.ReportId);

            // Aynı ihbarda tek açık talep; aynı anda iki talep gelirse ikincisi veritabanında reddedilir
            entity.HasIndex(infoRequest => infoRequest.ReportId, "IX_ReportInfoRequests_ReportId_Open")
                .IsUnique()
                .HasFilter("\"AnsweredAt\" IS NULL");

            entity.HasOne<Report>()
                .WithMany()
                .HasForeignKey(infoRequest => infoRequest.ReportId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
