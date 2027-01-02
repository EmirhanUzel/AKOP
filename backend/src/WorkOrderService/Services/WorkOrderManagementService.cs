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
    private readonly IFieldTeamRepository _teamRepository;

    public WorkOrderManagementService(
        IWorkOrderRepository repository,
        IRoutingClient routingClient,
        IReportClient reportClient,
        IIdentityClient identityClient,
        IFieldTeamRepository teamRepository)
    {
        _repository = repository;
        _teamRepository = teamRepository;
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
            await ScopeAsync(actor),
            statusFilter,
            reportId);

        return workOrders.Select(workOrder => ToDto(workOrder, includeEvents: false)).ToList();
    }

    public async Task<WorkOrderResponseDto> GetAsync(Guid workOrderId, Actor actor)
    {
        var workOrder = await _repository.GetWithEventsAsync(workOrderId, actor.OrganizationId);

        if (workOrder == null || !CanSee(workOrder, actor, await ScopeAsync(actor)))
        {
            throw new KeyNotFoundException("İş emri bulunamadı.");
        }

        return ToDto(workOrder, includeEvents: true);
    }

    public async Task<WorkOrderResponseDto> ChangeStatusAsync(Guid workOrderId, ChangeWorkOrderStatusDto dto, Actor actor)
    {
        var target = ParseStatus(dto.Status);
        var note = Optional(dto.Note, "Not", MaxNoteLength);
        var scope = await ScopeAsync(actor);
        var workOrder = await GetEditableAsync(workOrderId, actor, scope);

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

        if (WorkOrderTransitions.RequiresTeamOrPerson(target) && workOrder.AssignedTeamId == null && workOrder.AssignedToUserId == null)
        {
            throw new InvalidOperationException("Önce iş emrini bir ekibe ya da personele atayın.");
        }

        var now = DateTime.UtcNow;

        // Ekibe gelen işi ekipten biri başlatırsa iş onun olur ("üstlendi"); başkası başlatamaz
        if (WorkOrderTransitions.RequiresPerson(target) && workOrder.AssignedToUserId == null)
        {
            if (scope?.TeamId == null || scope.TeamId != workOrder.AssignedTeamId)
            {
                throw new InvalidOperationException("Önce işi ekipten bir personele verin.");
            }

            var member = (await _teamRepository.FindMemberAsync(actor.OrganizationId, actor.UserId))!;
            await EnsureCanTakeWorkAsync(member, actor.OrganizationId, actor.UserId, member.Name, now);

            _repository.AddEvent(new WorkOrderEvent
            {
                WorkOrderId = workOrder.Id,
                Type = WorkOrderEventType.Assigned,
                Note = $"{member.Name} üstlendi",
                ByUserId = actor.UserId,
                CreatedAt = now.AddTicks(-10)
            });

            workOrder.AssignedToUserId = member.UserId;
            workOrder.AssignedToName = member.Name;
        }

        // İş bitti: ihbar (grubuyla) "Çözüldü" olur. ReportService kapalıysa ya da ihbar artık bu birimde değilse
        // iş emri tamamlanmaz; vatandaş "Devam eden" görürken iş emri kapanmış olmasın
        if (target == WorkOrderStatus.Completed)
        {
            await _reportClient.ResolveAsync(workOrder.ReportId, workOrder.OrganizationId, workOrder.DepartmentId);
        }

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
            workOrder.AssignedTeamId = null;
        }

        workOrder.Status = target;
        workOrder.UpdatedAt = now;
        workOrder.ClosedAt = WorkOrderTransitions.IsClosed(target) ? now : null;

        await _repository.SaveChangesAsync();

        return ToDto(workOrder, includeEvents: false);
    }

    // Birim işi bir ekibe, bir kişiye ya da ekipten bir kişiye verir; başka ekibe de aktarabilir.
    // Ekip sorumlusu yalnızca ekibine gelen işi ekibinden birine verir. İlk atamada iş emri "Atandı" olur.
    // Ekibin kapasitesi (üyelerin toplam kapasitesi) ve kişinin müsaitliği/kapasitesi kontrol edilir (409, nedeniyle)
    public async Task<WorkOrderResponseDto> AssignAsync(
        Guid workOrderId, AssignWorkOrderDto dto, Actor actor, string authorizationHeader)
    {
        var scope = await ScopeAsync(actor);

        if (!actor.IsDepartment && scope?.IsLeader != true)
        {
            throw new UnauthorizedAccessException("İşi birim ya da ekip sorumlusu atar.");
        }

        var userId = string.IsNullOrWhiteSpace(dto.UserId) ? null : dto.UserId.Trim();

        if (userId == null && dto.TeamId == null)
        {
            throw new ArgumentException("Ekip ya da personel seçin.");
        }

        var workOrder = await GetEditableAsync(workOrderId, actor, scope);

        if (WorkOrderTransitions.IsClosed(workOrder.Status))
        {
            throw new InvalidOperationException("Kapanmış iş emri atanamaz.");
        }

        var member = userId == null ? null : await _teamRepository.FindMemberAsync(actor.OrganizationId, userId);
        FieldTeam? team;

        if (!actor.IsDepartment)
        {
            // Ekip sorumlusu: iş ekibinde, kişi ekibinden
            if (workOrder.AssignedTeamId != scope!.TeamId)
            {
                throw new UnauthorizedAccessException("Yalnızca ekibinize gelen işi dağıtabilirsiniz.");
            }

            if (dto.TeamId != null && dto.TeamId != scope.TeamId)
            {
                throw new UnauthorizedAccessException("İşi başka ekibe yalnızca birim aktarabilir.");
            }

            if (userId == null || member == null || member.TeamId != scope.TeamId)
            {
                throw new ArgumentException("Personel ekibinizde değil.");
            }

            team = await _teamRepository.GetForUpdateAsync(member.TeamId, actor.OrganizationId);
        }
        else if (dto.TeamId != null)
        {
            team = await _teamRepository.GetForUpdateAsync(dto.TeamId.Value, actor.OrganizationId);

            if (team == null || team.DepartmentId != workOrder.DepartmentId)
            {
                throw new KeyNotFoundException("Ekip bulunamadı.");
            }

            if (userId != null && member?.TeamId != team.Id)
            {
                throw new ArgumentException($"Personel {team.Name} ekibinde değil.");
            }
        }
        else
        {
            if (member != null && member.Team.DepartmentId != workOrder.DepartmentId)
            {
                throw new ArgumentException($"Personel başka birimin ekibinde ({member.Team.Name}).");
            }

            team = member == null ? null : await _teamRepository.GetForUpdateAsync(member.TeamId, actor.OrganizationId);
        }

        // Ekipte olmayan kişi kurumun saha personeli olmalı (IdentityService); ekiptekinin adı üyelik kaydında
        var name = member?.Name;

        if (userId != null && member == null)
        {
            var staff = (await _identityClient.GetFieldStaffAsync(authorizationHeader))
                .FirstOrDefault(item => item.Id == userId)
                ?? throw new ArgumentException("Personel bu kurumun saha personeli değil.");
            name = string.IsNullOrWhiteSpace(staff.FullName) ? userId : staff.FullName;
        }

        if (workOrder.AssignedTeamId == team?.Id && workOrder.AssignedToUserId == userId)
        {
            throw new ArgumentException(userId == null ? "İş emri zaten bu ekipte." : "İş emri zaten bu personelde.");
        }

        if (userId == null && workOrder.Status is WorkOrderStatus.InProgress or WorkOrderStatus.OnHold)
        {
            throw new InvalidOperationException("Sahadaki iş kişisiz bırakılamaz; önce geri alın.");
        }

        var now = DateTime.UtcNow;

        if (team != null && team.Id != workOrder.AssignedTeamId)
        {
            await EnsureTeamHasRoomAsync(team, actor.OrganizationId);
        }

        if (userId != null && userId != workOrder.AssignedToUserId)
        {
            await EnsureCanTakeWorkAsync(member, actor.OrganizationId, userId, name!, now);
        }

        var previous = await LabelAsync(workOrder.AssignedTeamId, workOrder.AssignedToName, actor.OrganizationId);
        var next = Label(team?.Name, name);

        _repository.AddEvent(new WorkOrderEvent
        {
            WorkOrderId = workOrder.Id,
            Type = WorkOrderEventType.Assigned,
            Note = previous == null ? next : $"{previous} → {next}",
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

        workOrder.AssignedTeamId = team?.Id;
        workOrder.AssignedToUserId = userId;
        workOrder.AssignedToName = name;
        workOrder.UpdatedAt = now;

        await _repository.SaveChangesAsync();

        return ToDto(workOrder, includeEvents: false);
    }

    // Ekibin açık işi üyelerinin toplam kapasitesine ulaştıysa, ekip pasifse ya da üyesi yoksa yeni iş alamaz
    private async Task EnsureTeamHasRoomAsync(FieldTeam team, Guid organizationId)
    {
        if (!team.IsActive)
        {
            throw new InvalidOperationException($"{team.Name} ekibi pasif.");
        }

        if (team.Members.Count == 0)
        {
            throw new InvalidOperationException($"{team.Name} ekibinde üye yok.");
        }

        var capacity = team.Members.Sum(item => item.MaxOpenWorkOrders);
        var open = (await _teamRepository.CountOpenByTeamAsync(organizationId, new[] { team.Id }))
            .GetValueOrDefault(team.Id).Open;

        if (open >= capacity)
        {
            throw new InvalidOperationException($"{team.Name} ekibinin kapasitesi dolu ({open}/{capacity} açık iş).");
        }
    }

    // Kişi yeni iş alabilir mi (ekip pasif, müsait değil, izinli, kapasitesi dolu); alamıyorsa 409 ve nedeni
    private async Task EnsureCanTakeWorkAsync(TeamMember? member, Guid organizationId, string userId, string name, DateTime now)
    {
        var open = (await _teamRepository.CountOpenWorkOrdersAsync(organizationId, new[] { userId })).GetValueOrDefault(userId);
        var leaves = await _teamRepository.GetLeavesAsync(organizationId, new[] { userId }, now);
        var reason = StaffAvailability.WhyCannotTakeWork(member, userId, leaves, open, now);

        if (reason != null)
        {
            throw new InvalidOperationException($"{name} bu işi alamaz: {reason}");
        }
    }

    // Geçmişteki atama notu: "Asfalt Ekibi 1 · Ali Yılmaz"
    private async Task<string?> LabelAsync(Guid? teamId, string? personName, Guid organizationId)
    {
        if (teamId == null && personName == null)
        {
            return null;
        }

        var team = teamId == null ? null : await _teamRepository.GetForUpdateAsync(teamId.Value, organizationId);

        return Label(team?.Name, personName);
    }

    private static string Label(string? teamName, string? personName) =>
        string.Join(" · ", new[] { teamName, personName }.Where(part => !string.IsNullOrWhiteSpace(part)));

    public async Task<WorkOrderResponseDto> AddCommentAsync(Guid workOrderId, AddWorkOrderCommentDto dto, Actor actor)
    {
        var note = Required(dto.Note, "Not", MaxNoteLength);
        var workOrder = await GetEditableAsync(workOrderId, actor, await ScopeAsync(actor));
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
    private async Task<WorkOrder> GetEditableAsync(Guid workOrderId, Actor actor, FieldStaffScope? scope)
    {
        var workOrder = await _repository.GetForUpdateAsync(workOrderId, actor.OrganizationId);

        if (workOrder == null || !CanSee(workOrder, actor, scope))
        {
            throw new KeyNotFoundException("İş emri bulunamadı.");
        }

        if (actor.IsOrganizationManager)
        {
            throw new UnauthorizedAccessException("Kurum hesabı iş emirlerini yalnızca izleyebilir.");
        }

        return workOrder;
    }

    private static bool CanSee(WorkOrder workOrder, Actor actor, FieldStaffScope? scope)
    {
        if (actor.IsDepartment)
        {
            return workOrder.DepartmentId == actor.DepartmentId;
        }

        if (actor.IsFieldStaff)
        {
            return scope != null && scope.CanSee(workOrder);
        }

        return actor.IsOrganizationManager;
    }

    // Saha personelinin ekibi ve ekip sorumlusu olup olmadığı (token'da birim yok; ekip üyeliğinden okunur)
    private async Task<FieldStaffScope?> ScopeAsync(Actor actor)
    {
        if (!actor.IsFieldStaff)
        {
            return null;
        }

        var member = await _teamRepository.FindMemberAsync(actor.OrganizationId, actor.UserId);

        return new FieldStaffScope(actor.UserId, member?.TeamId, member != null && member.Team.LeaderUserId == actor.UserId);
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
            AssignedTeamId = workOrder.AssignedTeamId,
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
