using WorkOrderService.DTOs;

namespace WorkOrderService.Services;

public interface IWorkOrderService
{
    Task<WorkOrderResponseDto> CreateAsync(CreateWorkOrderDto dto, Actor actor);
    Task<List<WorkOrderResponseDto>> ListAsync(Actor actor, string? status, Guid? reportId);
    Task<WorkOrderResponseDto> GetAsync(Guid workOrderId, Actor actor);
    Task<WorkOrderResponseDto> ChangeStatusAsync(Guid workOrderId, ChangeWorkOrderStatusDto dto, Actor actor);
    Task<WorkOrderResponseDto> AssignAsync(Guid workOrderId, AssignWorkOrderDto dto, Actor actor, string authorizationHeader);
    Task<WorkOrderResponseDto> AddCommentAsync(Guid workOrderId, AddWorkOrderCommentDto dto, Actor actor);
}
