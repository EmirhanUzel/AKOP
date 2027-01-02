using WorkOrderService.DTOs;

namespace WorkOrderService.Services;

public interface IFieldTeamService
{
    // categoryCode verilirse o kategoriye bakan ekipler önce, sonra en boş olanlar ("kime atayayım")
    Task<List<TeamResponseDto>> ListAsync(Actor actor, string? categoryCode);
    Task<TeamResponseDto> GetAsync(Guid teamId, Actor actor);
    Task<MyTeamDto> GetMineAsync(Actor actor);
    Task<TeamResponseDto> CreateAsync(CreateTeamDto dto, Actor actor, string authorizationHeader);
    Task<TeamResponseDto> UpdateAsync(Guid teamId, UpdateTeamDto dto, Actor actor, string authorizationHeader);
    Task<TeamResponseDto> AddMemberAsync(Guid teamId, AddTeamMemberDto dto, Actor actor, string authorizationHeader);
    Task<TeamResponseDto> UpdateMemberAsync(Guid teamId, string userId, UpdateTeamMemberDto dto, Actor actor);
    Task<TeamResponseDto> RemoveMemberAsync(Guid teamId, string userId, Actor actor);
    Task<List<LeaveDto>> ListLeavesAsync(Actor actor);
    Task<LeaveDto> CreateLeaveAsync(CreateLeaveDto dto, Actor actor);
    Task DeleteLeaveAsync(Guid leaveId, Actor actor);
}
