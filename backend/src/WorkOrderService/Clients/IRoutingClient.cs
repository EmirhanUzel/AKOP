namespace WorkOrderService.Clients;

public record AcceptedBy(Guid? OrganizationId, Guid? DepartmentId);

public interface IRoutingClient
{
    // İhbarı üstlenen kurum ve birim; kimse üstlenmediyse ikisi de null (GET /internal/routes?reportIds=)
    Task<AcceptedBy> GetAcceptedByAsync(Guid reportId);
}
