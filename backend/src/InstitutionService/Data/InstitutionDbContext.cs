using Microsoft.EntityFrameworkCore;
using InstitutionService.Models;

namespace InstitutionService.Data;

public class InstitutionDbContext : DbContext
{
    public InstitutionDbContext(DbContextOptions<InstitutionDbContext> options)
        : base(options)
    {
    }

    public DbSet<OrganizationType> OrganizationTypes { get; set; } = null!;

    public DbSet<Organization> Organizations { get; set; } = null!;

    public DbSet<Department> Departments { get; set; } = null!;

    public DbSet<MapNote> MapNotes { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<OrganizationType>(entity =>
        {
            entity.Property(organizationType => organizationType.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(organizationType => organizationType.NormalizedName)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasIndex(organizationType => organizationType.NormalizedName)
                .IsUnique();
        });

        modelBuilder.Entity<Organization>(entity =>
        {
            entity.HasKey(organization => organization.Id);

            entity.Property(organization => organization.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(organization => organization.NormalizedName)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(organization => organization.City)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(organization => organization.District)
                .HasMaxLength(100);

            entity.Property(organization => organization.ProfileInfo)
                .HasMaxLength(1000);

            entity.Property(organization => organization.CreatedAt)
                .IsRequired();

            entity.HasIndex(organization => new
                {
                    organization.NormalizedName,
                    organization.OrganizationTypeId,
                    organization.City
                })
                .IsUnique();

            entity.HasOne(organization => organization.OrganizationType)
                .WithMany()
                .HasForeignKey(organization => organization.OrganizationTypeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Department>(entity =>
        {
            entity.HasKey(department => department.Id);

            entity.Property(department => department.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(department => department.NormalizedName)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(department => department.CategoryCodes)
                .IsRequired();

            entity.Property(department => department.CreatedAt)
                .IsRequired();

            entity.HasIndex(department => new
                {
                    department.OrganizationId,
                    department.NormalizedName
                })
                .IsUnique();

            entity.HasOne(department => department.Organization)
                .WithMany()
                .HasForeignKey(department => department.OrganizationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MapNote>(entity =>
        {
            entity.HasKey(note => note.Id);

            entity.Property(note => note.Text)
                .IsRequired()
                .HasMaxLength(300);

            entity.Property(note => note.CreatedByUserId)
                .IsRequired()
                .HasMaxLength(450);

            entity.Property(note => note.CreatedByName)
                .IsRequired()
                .HasMaxLength(256);

            entity.Property(note => note.CreatedAt)
                .IsRequired();

            entity.HasIndex(note => note.OrganizationId);

            entity.HasOne(note => note.Organization)
                .WithMany()
                .HasForeignKey(note => note.OrganizationId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
