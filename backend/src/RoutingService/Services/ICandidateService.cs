using RoutingService.DTOs;

namespace RoutingService.Services;

public interface ICandidateService
{
    Task<List<CandidateResponseDto>> GetMineAsync(Guid organizationId);
    Task<CandidateResponseDto> AcceptAsync(Guid candidateId, Guid organizationId, string userId);
    Task<CandidateResponseDto> RejectAsync(Guid candidateId, Guid organizationId, string userId, string reason);
    Task<CandidateResponseDto> ChangeDepartmentAsync(
        Guid candidateId, Guid organizationId, string userId, Guid departmentId, string authorizationHeader);
}
