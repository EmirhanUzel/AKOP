using WorkOrderService.Models;

namespace WorkOrderService.Repositories;

public interface IFieldTeamRepository
{
    // Kurumun ekipleri (departmentId verilirse yalnızca o birimin), üyeleri ve uzmanlıklarıyla
    Task<List<FieldTeam>> ListAsync(Guid organizationId, Guid? departmentId);
    Task<FieldTeam?> GetForUpdateAsync(Guid teamId, Guid organizationId);

    // Kişinin kurumdaki ekip üyeliği (ekibiyle); ekipte değilse null
    Task<TeamMember?> FindMemberAsync(Guid organizationId, string userId);

    // Kişi başına açık iş emri sayısı (kapasite)
    Task<Dictionary<string, int>> CountOpenWorkOrdersAsync(Guid organizationId, IReadOnlyCollection<string> userIds);

    // Ekip başına açık iş emri sayısı ve bunlardan henüz kimseye verilmemiş olanlar
    Task<Dictionary<Guid, (int Open, int Unassigned)>> CountOpenByTeamAsync(Guid organizationId, IReadOnlyCollection<Guid> teamIds);

    // Kişilerin, verilen andan sonra biten izinleri (süren ve gelecek)
    Task<List<StaffLeave>> GetLeavesAsync(Guid organizationId, IReadOnlyCollection<string> userIds, DateTime endsAfter);
    Task<StaffLeave?> GetLeaveForUpdateAsync(Guid leaveId, Guid organizationId);

    void AddTeam(FieldTeam team);
    void AddMember(TeamMember member);
    void RemoveMember(TeamMember member);
    void AddLeave(StaffLeave leave);
    void RemoveLeave(StaffLeave leave);
    Task SaveChangesAsync();
}
