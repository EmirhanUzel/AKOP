using Microsoft.EntityFrameworkCore;

using WorkOrderService.Clients;
using WorkOrderService.DTOs;
using WorkOrderService.Models;
using WorkOrderService.Repositories;

namespace WorkOrderService.Services;

// İş emri kuralları. Hata türleri controller'da HTTP koduna çevrilir:
// KeyNotFound → 404 (görmediği iş emri), Unauthorized → 403, Argument → 400, InvalidOperation → 409
// Sınıf adı servis (proje) adıyla çakışmasın diye "Management"
public class WorkOrderManagementService : IWorkOrderService
{
    public const int MaxTitleLength = 200;
    public const int MaxDescriptionLength = 2000;
    public const int MaxNoteLength = 1000;

    // Saha personeli yalnızca işin akışını ilerletir; atama, geri alma ve iptal birimin işi
    private static readonly WorkOrderStatus[] FieldStaffMoves =
    {
        WorkOrderStatus.InProgress, WorkOrderStatus.OnHold, WorkOrderStatus.Completed
    };

    private readonly IWorkOrderRepository _repository;
    private readonly IRoutingClient _routingClient;
    private readonly IReportClient _reportClient;
    private readonly IIdentityClient _identityClient;

    public WorkOrderManagementService(
        IWorkOrderRepository repository,
        IRoutingClient routingClient,
        IReportClient reportClient,
        IIdentityClient identityClient)
    {
        _repository = repository;
        _routingClient = routingClient;
        _reportClient = reportClient;
        _identityClient = identityClient;
    }

    // İş emri yalnızca birimin üstlendiği ihbar için açılır (RoutingService'ten okunur)
    public async Task<WorkOrderResponseDto> CreateAsync(CreateWorkOrderDto dto, Actor actor)
    {
        if (!actor.IsDepartment)
        {
            throw new UnauthorizedAccessException("İş emrini yalnızca birim hesabı açabilir.");
        }

        if (dto.ReportId == Guid.Empty)
        {
            throw new ArgumentException("İhbar zorunludur.");
        }

        var title = Required(dto.Title, "Başlık", MaxTitleLength);
        var description = Optional(dto.Description, "Açıklama", MaxDescriptionLength);

        if (await _repository.HasOpenForReportAsync(dto.ReportId))
        {
            throw new InvalidOperationException("Bu ihbarın açık bir iş emri zaten var.");
        }

        var accepted = await _routingClient.GetAcceptedByAsync(dto.ReportId);

        if (accepted.OrganizationId != actor.OrganizationId || accepted.DepartmentId != actor.DepartmentId)
        {
            throw new InvalidOperationException("İş emri yalnızca biriminizin üstlendiği ihbar için açılabilir.");
        }

        var now = DateTime.UtcNow;
        var workOrder = new WorkOrder
        {
            ReportId = dto.ReportId,
            OrganizationId = actor.OrganizationId,
            DepartmentId = actor.DepartmentId!.Value,
            Title = title,
            Description = description,
            DueAt = dto.DueAt?.ToUniversalTime(),
            CreatedByUserId = actor.UserId,
            CreatedAt = now,
            UpdatedAt = now
        };

        _repository.Add(workOrder);
        _repository.AddEvent(new WorkOrderEvent
        {
            WorkOrderId = workOrder.Id,
            Type = WorkOrderEventType.Created,
            ToStatus = WorkOrderStatus.Created,
            ByUserId = actor.UserId,
            CreatedAt = now
        });

        try
        {
            await _repository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Aynı anda iki istek: veritabanındaki "tek açık iş emri" indeksi ikincisini düşürür
            throw new InvalidOperationException("Bu ihbarın açık bir iş emri zaten var.");
        }

        return ToDto(workOrder, includeEvents: false);
    }

    public async Task<List<WorkOrderResponseDto>> ListAsync(Actor actor, string? status, Guid? reportId)
    {
        WorkOrderStatus? statusFilter = status == null ? null : ParseStatus(status);

        var workOrders = await _repository.ListAsync(
            actor.OrganizationId,
            actor.IsDepartment ? actor.DepartmentId : null,
            actor.IsFieldStaff ? actor.UserId : null,
            statusFilter,
            reportId);

        return workOrders.Select(workOrder => ToDto(workOrder, includeEvents: false)).ToList();
    }

    public async Task<WorkOrderResponseDto> GetAsync(Guid workOrderId, Actor actor)
    {
        var workOrder = await _repository.GetWithEventsAsync(workOrderId, actor.OrganizationId);

        if (workOrder == null || !CanSee(workOrder, actor))
        {
            throw new KeyNotFoundException("İş emri bulunamadı.");
        }

        return ToDto(workOrder, includeEvents: true);
    }

    public async Task<WorkOrderResponseDto> ChangeStatusAsync(Guid workOrderId, ChangeWorkOrderStatusDto dto, Actor actor)
    {
        var target = ParseStatus(dto.Status);
        var note = Optional(dto.Note, "Not", MaxNoteLength);
        var workOrder = await GetEditableAsync(workOrderId, actor);

        if (actor.IsFieldStaff && !FieldStaffMoves.Contains(target))
        {
            throw new UnauthorizedAccessException("Saha personeli iş emrini yalnızca başlatabilir, bekletebilir ya da tamamlayabilir.");
        }

        if (!WorkOrderTransitions.CanMove(workOrder.Status, target))
        {
            throw new InvalidOperationException($"İş emri {Label(workOrder.Status)} durumundan {Label(target)} durumuna geçemez.");
        }

        if (WorkOrderTransitions.RequiresNote(target) && note == null)
        {
            throw new ArgumentException($"{Label(target)} için neden yazılmalıdır.");
        }

        if (WorkOrderTransitions.RequiresAssignee(target) && workOrder.AssignedToUserId == null)
        {
            throw new InvalidOperationException("Önce iş emrine personel atayın.");
        }

        // İş bitti: ihbar (grubuyla) "Çözüldü" olur. ReportService kapalıysa ya da ihbar artık bu birimde değilse
        // iş emri tamamlanmaz; vatandaş "Devam eden" görürken iş emri kapanmış olmasın
        if (target == WorkOrderStatus.Completed)
        {
            await _reportClient.ResolveAsync(workOrder.ReportId, workOrder.OrganizationId, workOrder.DepartmentId);
        }

        var now = DateTime.UtcNow;

        _repository.AddEvent(new WorkOrderEvent
        {
            WorkOrderId = workOrder.Id,
            Type = WorkOrderEventType.StatusChanged,
            FromStatus = workOrder.Status,
            ToStatus = target,
            Note = note,
            ByUserId = actor.UserId,
            CreatedAt = now
        });

        // Atamaya geri dönülürse personel bırakılır; yeniden atanması gerekir
        if (target == WorkOrderStatus.Created)
        {
            workOrder.AssignedToUserId = null;
            workOrder.AssignedToName = null;
        }

        workOrder.Status = target;
        workOrder.UpdatedAt = now;
        workOrder.ClosedAt = WorkOrderTransitions.IsClosed(target) ? now : null;

        await _repository.SaveChangesAsync();

        return ToDto(workOrder, includeEvents: false);
    }

    // İlk atamada iş emri "Atandı" olur; sonrakilerde yalnızca personel değişir.
    // Personel kurumun saha personeli olmalı (IdentityService); adı da oradan alınır
    public async Task<WorkOrderResponseDto> AssignAsync(
        Guid workOrderId, AssignWorkOrderDto dto, Actor actor, string authorizationHeader)
    {
        if (!actor.IsDepartment)
        {
            throw new UnauthorizedAccessException("Personeli yalnızca birim hesabı atayabilir.");
        }

        var userId = Required(dto.UserId, "Personel", 450);
        var workOrder = await GetEditableAsync(workOrderId, actor);
        var staff = (await _identityClient.GetFieldStaffAsync(authorizationHeader))
            .FirstOrDefault(item => item.Id == userId)
            ?? throw new ArgumentException("Personel bu kurumun saha personeli değil.");
        var name = string.IsNullOrWhiteSpace(staff.FullName) ? userId : staff.FullName;

        if (WorkOrderTransitions.IsClosed(workOrder.Status))
        {
            throw new InvalidOperationException("Kapanmış iş emrine personel atanamaz.");
        }

        if (workOrder.AssignedToUserId == userId)
        {
            throw new ArgumentException("İş emri zaten bu personelde.");
        }

        var now = DateTime.UtcNow;

        _repository.AddEvent(new WorkOrderEvent
        {
            WorkOrderId = workOrder.Id,
            Type = WorkOrderEventType.Assigned,
            Note = workOrder.AssignedToName == null ? name : $"{workOrder.AssignedToName} → {name}",
            ByUserId = actor.UserId,
            CreatedAt = now
        });

        if (workOrder.Status == WorkOrderStatus.Created)
        {
            _repository.AddEvent(new WorkOrderEvent
            {
                WorkOrderId = workOrder.Id,
                Type = WorkOrderEventType.StatusChanged,
                FromStatus = WorkOrderStatus.Created,
                ToStatus = WorkOrderStatus.Assigned,
                ByUserId = actor.UserId,
                // Atama kaydından sonra sıralansın; PostgreSQL mikrosaniye tutar, 1 µs yeter
                CreatedAt = now.AddTicks(10)
            });

            workOrder.Status = WorkOrderStatus.Assigned;
        }

        workOrder.AssignedToUserId = userId;
        workOrder.AssignedToName = name;
        workOrder.UpdatedAt = now;

        await _repository.SaveChangesAsync();

        return ToDto(workOrder, includeEvents: false);
    }

    public async Task<WorkOrderResponseDto> AddCommentAsync(Guid workOrderId, AddWorkOrderCommentDto dto, Actor actor)
    {
        var note = Required(dto.Note, "Not", MaxNoteLength);
        var workOrder = await GetEditableAsync(workOrderId, actor);
        var now = DateTime.UtcNow;

        _repository.AddEvent(new WorkOrderEvent
        {
            WorkOrderId = workOrder.Id,
            Type = WorkOrderEventType.Comment,
            Note = note,
            ByUserId = actor.UserId,
            CreatedAt = now
        });

        workOrder.UpdatedAt = now;
        await _repository.SaveChangesAsync();

        return ToDto(workOrder, includeEvents: false);
    }

    // Kurum yöneticisi izler, değiştiremez. Birim kendi birimindekini, saha personeli kendine atananı değiştirir
    private async Task<WorkOrder> GetEditableAsync(Guid workOrderId, Actor actor)
    {
        var workOrder = await _repository.GetForUpdateAsync(workOrderId, actor.OrganizationId);

        if (workOrder == null || !CanSee(workOrder, actor))
        {
            throw new KeyNotFoundException("İş emri bulunamadı.");
        }

        if (actor.IsOrganizationManager)
        {
            throw new UnauthorizedAccessException("Kurum hesabı iş emirlerini yalnızca izleyebilir.");
        }

        return workOrder;
    }

    private static bool CanSee(WorkOrder workOrder, Actor actor)
    {
        if (actor.IsDepartment)
        {
            return workOrder.DepartmentId == actor.DepartmentId;
        }

        if (actor.IsFieldStaff)
        {
            return workOrder.AssignedToUserId == actor.UserId;
        }

        return actor.IsOrganizationManager;
    }

    private static WorkOrderStatus ParseStatus(string value)
    {
        if (!Enum.TryParse<WorkOrderStatus>(value, ignoreCase: true, out var status) || !Enum.IsDefined(status)
            || int.TryParse(value, out _))
        {
            throw new ArgumentException("Geçersiz durum.");
        }

        return status;
    }

    private static string Required(string? value, string field, int maxLength)
    {
        return Optional(value, field, maxLength) ?? throw new ArgumentException($"{field} boş olamaz.");
    }

    private static string? Optional(string? value, string field, int maxLength)
    {
        var trimmed = value?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"{field} en fazla {maxLength} karakter olabilir.");
        }

        return trimmed;
    }

    private static string Label(WorkOrderStatus status) => status switch
    {
        WorkOrderStatus.Created => "Oluşturuldu",
        WorkOrderStatus.Assigned => "Atandı",
        WorkOrderStatus.InProgress => "Sahada",
        WorkOrderStatus.OnHold => "Beklemede",
        WorkOrderStatus.Completed => "Tamamlandı",
        WorkOrderStatus.Cancelled => "İptal",
        _ => status.ToString()
    };

    private static WorkOrderResponseDto ToDto(WorkOrder workOrder, bool includeEvents)
    {
        return new WorkOrderResponseDto
        {
            Id = workOrder.Id,
            ReportId = workOrder.ReportId,
            OrganizationId = workOrder.OrganizationId,
            DepartmentId = workOrder.DepartmentId,
            Title = workOrder.Title,
            Description = workOrder.Description,
            Status = workOrder.Status.ToString(),
            AssignedToUserId = workOrder.AssignedToUserId,
            AssignedToName = workOrder.AssignedToName,
            DueAt = workOrder.DueAt,
            IsOverdue = workOrder.DueAt < DateTime.UtcNow && !WorkOrderTransitions.IsClosed(workOrder.Status),
            CreatedAt = workOrder.CreatedAt,
            UpdatedAt = workOrder.UpdatedAt,
            ClosedAt = workOrder.ClosedAt,
            NextStatuses = WorkOrderTransitions.From(workOrder.Status).Select(status => status.ToString()).ToList(),
            Events = includeEvents
                ? workOrder.Events
                    .OrderBy(workOrderEvent => workOrderEvent.CreatedAt)
                    .Select(workOrderEvent => new WorkOrderEventDto
                    {
                        Id = workOrderEvent.Id,
                        Type = workOrderEvent.Type.ToString(),
                        FromStatus = workOrderEvent.FromStatus?.ToString(),
                        ToStatus = workOrderEvent.ToStatus?.ToString(),
                        Note = workOrderEvent.Note,
                        ByUserId = workOrderEvent.ByUserId,
                        CreatedAt = workOrderEvent.CreatedAt
                    })
                    .ToList()
                : new List<WorkOrderEventDto>()
        };
    }
}
