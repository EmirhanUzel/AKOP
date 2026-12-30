using RoutingService.DTOs;

namespace RoutingService.Services;

public interface ICandidateService
{
    // departmentId verilirse (birim hesabı) yalnızca o birimin adayları
    Task<List<CandidateResponseDto>> GetMineAsync(Guid organizationId, Guid? departmentId = null);
    Task<CandidateResponseDto> AcceptAsync(Guid candidateId, Guid organizationId, Guid departmentId, string userId);
    Task<CandidateResponseDto> RejectAsync(Guid candidateId, Guid organizationId, Guid departmentId, string userId, string reason);
    Task<CandidateResponseDto> ChangeDepartmentAsync(
        Guid candidateId, Guid organizationId, string userId, Guid departmentId, string authorizationHeader);
}
