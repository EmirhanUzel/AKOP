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

    public DbSet<FieldTeam> FieldTeams { get; set; } = null!;

    public DbSet<TeamMember> TeamMembers { get; set; } = null!;

    public DbSet<TeamSkill> TeamSkills { get; set; } = null!;

    public DbSet<StaffLeave> StaffLeaves { get; set; } = null!;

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

            // Kişinin ve ekibin açık iş sayısı (kapasite) bu iki indeksle sayılır
            entity.HasIndex(workOrder => new { workOrder.AssignedToUserId, workOrder.Status });
            entity.HasIndex(workOrder => new { workOrder.AssignedTeamId, workOrder.Status });

            // Ekip silinmez (pasif yapılır); yine de silinirse iş emri ekipsiz kalır, geçmiş bozulmaz
            entity.HasOne<FieldTeam>()
                .WithMany()
                .HasForeignKey(workOrder => workOrder.AssignedTeamId)
                .OnDelete(DeleteBehavior.SetNull);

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

        modelBuilder.Entity<FieldTeam>(entity =>
        {
            entity.HasKey(team => team.Id);

            entity.Property(team => team.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(team => team.LeaderUserId)
                .HasMaxLength(450);

            // Mevcut ekipler migration'da hafta içi 08:00–17:00 olur
            entity.Property(team => team.WorkDays)
                .HasDefaultValue(FieldTeam.WeekdaysMask);

            entity.Property(team => team.WorkStartsAt)
                .HasDefaultValue(new TimeOnly(8, 0));

            entity.Property(team => team.WorkEndsAt)
                .HasDefaultValue(new TimeOnly(17, 0));

            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_FieldTeams_WorkDays", "\"WorkDays\" BETWEEN 1 AND 127");
                table.HasCheckConstraint("CK_FieldTeams_WorkHours", "\"WorkStartsAt\" <> \"WorkEndsAt\"");
            });

            // Birimde aynı adla iki ekip olmasın
            entity.HasIndex(team => new { team.DepartmentId, team.Name })
                .IsUnique();

            entity.HasIndex(team => team.OrganizationId);

            entity.HasMany(team => team.Members)
                .WithOne(member => member.Team)
                .HasForeignKey(member => member.TeamId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(team => team.Skills)
                .WithOne(skill => skill.Team)
                .HasForeignKey(skill => skill.TeamId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TeamSkill>(entity =>
        {
            // Aynı kategori ekibe iki kez eklenmez
            entity.HasKey(skill => new { skill.TeamId, skill.CategoryCode });

            entity.Property(skill => skill.CategoryCode)
                .HasMaxLength(50);

            // "Bu kategoriye bakan ekipler" sorgusu (akıllı ekip önerisi)
            entity.HasIndex(skill => skill.CategoryCode);
        });

        modelBuilder.Entity<TeamMember>(entity =>
        {
            entity.HasKey(member => member.Id);

            entity.Property(member => member.UserId)
                .IsRequired()
                .HasMaxLength(450);

            entity.Property(member => member.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(member => member.Status)
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(member => member.StatusNote)
                .HasMaxLength(200);

            // Bir kişi kurumda aynı anda tek ekipte olur; iki istek yarışırsa ikincisi burada düşer
            entity.HasIndex(member => new { member.OrganizationId, member.UserId })
                .IsUnique();

            entity.ToTable(table => table.HasCheckConstraint(
                "CK_TeamMembers_MaxOpenWorkOrders", "\"MaxOpenWorkOrders\" BETWEEN 1 AND 50"));
        });

        modelBuilder.Entity<StaffLeave>(entity =>
        {
            entity.HasKey(leave => leave.Id);

            entity.Property(leave => leave.UserId)
                .IsRequired()
                .HasMaxLength(450);

            entity.Property(leave => leave.Reason)
                .HasMaxLength(200);

            entity.Property(leave => leave.CreatedByUserId)
                .IsRequired()
                .HasMaxLength(450);

            // Kişinin izinleri tarih sırasıyla okunur
            entity.HasIndex(leave => new { leave.OrganizationId, leave.UserId, leave.StartsAt });

            entity.ToTable(table => table.HasCheckConstraint(
                "CK_StaffLeaves_Range", "\"EndsAt\" > \"StartsAt\""));
        });
    }
}
