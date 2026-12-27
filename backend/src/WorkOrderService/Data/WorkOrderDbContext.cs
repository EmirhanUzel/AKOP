using Microsoft.EntityFrameworkCore;

using WorkOrderService.Models;

namespace WorkOrderService.Data;

public class WorkOrderDbContext : DbContext
{
    public WorkOrderDbContext(DbContextOptions<WorkOrderDbContext> options)
        : base(options)
    {
    }

    public DbSet<WorkOrder> WorkOrders { get; set; } = null!;

    public DbSet<WorkOrderEvent> WorkOrderEvents { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<WorkOrder>(entity =>
        {
            entity.HasKey(workOrder => workOrder.Id);

            entity.Property(workOrder => workOrder.Title)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(workOrder => workOrder.Description)
                .HasMaxLength(2000);

            entity.Property(workOrder => workOrder.Status)
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(workOrder => workOrder.AssignedToUserId)
                .HasMaxLength(450);

            entity.Property(workOrder => workOrder.AssignedToName)
                .HasMaxLength(200);

            entity.Property(workOrder => workOrder.CreatedByUserId)
                .IsRequired()
                .HasMaxLength(450);

            // Birimin iş listesi ve ihbarın iş emirleri bu iki sorguyla okunur
            entity.HasIndex(workOrder => new { workOrder.DepartmentId, workOrder.Status });
            entity.HasIndex(workOrder => workOrder.ReportId);

            // Bir ihbarın aynı anda tek açık iş emri olabilir; kapanınca (Completed/Cancelled) yenisi açılabilir
            entity.HasIndex(workOrder => workOrder.ReportId, "IX_WorkOrders_ReportId_Open")
                .IsUnique()
                .HasFilter("\"Status\" NOT IN ('Completed', 'Cancelled')");

            entity.HasMany(workOrder => workOrder.Events)
                .WithOne(workOrderEvent => workOrderEvent.WorkOrder)
                .HasForeignKey(workOrderEvent => workOrderEvent.WorkOrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WorkOrderEvent>(entity =>
        {
            entity.HasKey(workOrderEvent => workOrderEvent.Id);

            entity.Property(workOrderEvent => workOrderEvent.Type)
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(workOrderEvent => workOrderEvent.FromStatus)
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(workOrderEvent => workOrderEvent.ToStatus)
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(workOrderEvent => workOrderEvent.Note)
                .HasMaxLength(1000);

            entity.Property(workOrderEvent => workOrderEvent.ByUserId)
                .IsRequired()
                .HasMaxLength(450);

            entity.HasIndex(workOrderEvent => new { workOrderEvent.WorkOrderId, workOrderEvent.CreatedAt });
        });
    }
}
