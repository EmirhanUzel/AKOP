using Microsoft.EntityFrameworkCore;

using WorkOrderService.Clients;
using WorkOrderService.DTOs;
using WorkOrderService.Models;
using WorkOrderService.Repositories;

namespace WorkOrderService.Services;

// Saha ekipleri, üyeler, uzmanlık, müsaitlik ve izinler. Hata türleri controller'da HTTP koduna çevrilir:
// KeyNotFound → 404 (görmediği ekip), Unauthorized → 403, Argument → 400, InvalidOperation → 409
public class FieldTeamService : IFieldTeamService
{
    public const int MaxNameLength = 100;
    public const int MaxNoteLength = 200;
    public const int MaxCapacity = 50;
    public static readonly TimeSpan MaxLeaveLength = TimeSpan.FromDays(366);

    private readonly IFieldTeamRepository _repository;
    private readonly IIdentityClient _identityClient;
    private readonly IInstitutionClient _institutionClient;

    public FieldTeamService(IFieldTeamRepository repository, IIdentityClient identityClient, IInstitutionClient institutionClient)
    {
        _repository = repository;
        _identityClient = identityClient;
        _institutionClient = institutionClient;
    }

    public async Task<List<TeamResponseDto>> ListAsync(Actor actor, string? categoryCode)
    {
        var teams = await _repository.ListAsync(actor.OrganizationId, actor.IsDepartment ? actor.DepartmentId : null);
        var category = string.IsNullOrWhiteSpace(categoryCode) ? null : categoryCode.Trim();
        var items = await ToDtosAsync(teams, actor.OrganizationId, category);

        // "Kime atayayım": kategoriye bakan ekip önce, sonra aktif olan, sonra boş kapasitesi çok olan
        return items
            .OrderByDescending(team => team.MatchesCategory == true)
            .ThenByDescending(team => team.CanTakeWork)
            .ThenByDescending(team => team.AvailableMembers > 0)
            .ThenByDescending(team => team.Capacity - team.OpenWorkOrders)
            .ThenBy(team => team.Name)
            .ToList();
    }

    public async Task<TeamResponseDto> GetAsync(Guid teamId, Actor actor)
    {
        var team = await GetVisibleAsync(teamId, actor);

        return (await ToDtosAsync(new List<FieldTeam> { team }, actor.OrganizationId, null)).Single();
    }

    public async Task<TeamResponseDto> CreateAsync(CreateTeamDto dto, Actor actor, string authorizationHeader)
    {
        EnsureDepartment(actor);

        var name = Name(dto.Name);
        await EnsureUniqueNameAsync(name, null, actor);
        var categories = await CategoriesAsync(dto.CategoryCodes, actor, authorizationHeader);
        var now = DateTime.UtcNow;
        var team = new FieldTeam
        {
            OrganizationId = actor.OrganizationId,
            DepartmentId = actor.DepartmentId!.Value,
            Name = name,
            CreatedAt = now,
            UpdatedAt = now,
            Skills = categories.Select(code => new TeamSkill { CategoryCode = code }).ToList()
        };

        if (dto.WorkingHours != null)
        {
            ApplyWorkingHours(team, dto.WorkingHours);
        }

        _repository.AddTeam(team);
        await SaveAsync($"Biriminizde \"{name}\" adlı bir ekip zaten var.");

        return await GetAsync(team.Id, actor);
    }

    public async Task<TeamResponseDto> UpdateAsync(Guid teamId, UpdateTeamDto dto, Actor actor, string authorizationHeader)
    {
        var team = await GetEditableAsync(teamId, actor);
        var name = Name(dto.Name);
        await EnsureUniqueNameAsync(name, team.Id, actor);
        var categories = await CategoriesAsync(dto.CategoryCodes, actor, authorizationHeader);
        var leader = string.IsNullOrWhiteSpace(dto.LeaderUserId) ? null : dto.LeaderUserId.Trim();

        if (leader != null && team.Members.All(member => member.UserId != leader))
        {
            throw new ArgumentException("Ekip lideri ekibin üyelerinden biri olmalıdır.");
        }

        team.Name = name;
        team.IsActive = dto.IsActive;
        team.LeaderUserId = leader;

        if (dto.WorkingHours != null)
        {
            ApplyWorkingHours(team, dto.WorkingHours);
        }
        team.UpdatedAt = DateTime.UtcNow;

        // Uzmanlık listesi olduğu gibi değişir: çıkarılanlar silinir, yeniler eklenir
        team.Skills.RemoveAll(skill => !categories.Contains(skill.CategoryCode));

        foreach (var code in categories.Where(code => team.Skills.All(skill => skill.CategoryCode != code)))
        {
            team.Skills.Add(new TeamSkill { TeamId = team.Id, CategoryCode = code });
        }

        await SaveAsync($"Biriminizde \"{name}\" adlı bir ekip zaten var.");

        return await GetAsync(team.Id, actor);
    }

    // Kişi kurumun saha personeli olmalı (IdentityService) ve başka bir ekipte olmamalı
    public async Task<TeamResponseDto> AddMemberAsync(Guid teamId, AddTeamMemberDto dto, Actor actor, string authorizationHeader)
    {
        var team = await GetEditableAsync(teamId, actor);
        var userId = dto.UserId?.Trim() ?? "";

        if (userId.Length == 0)
        {
            throw new ArgumentException("Personel zorunludur.");
        }

        var capacity = Capacity(dto.MaxOpenWorkOrders ?? TeamMember.DefaultMaxOpenWorkOrders);
        var staff = (await _identityClient.GetFieldStaffAsync(authorizationHeader))
            .FirstOrDefault(item => item.Id == userId)
            ?? throw new ArgumentException("Personel bu kurumun saha personeli değil.");
        var existing = await _repository.FindMemberAsync(actor.OrganizationId, userId);

        if (existing != null)
        {
            throw new InvalidOperationException(existing.TeamId == team.Id
                ? "Personel zaten bu ekipte."
                : $"Personel \"{existing.Team.Name}\" ekibinde; önce oradan çıkarın.");
        }

        _repository.AddMember(new TeamMember
        {
            TeamId = team.Id,
            OrganizationId = actor.OrganizationId,
            UserId = userId,
            Name = string.IsNullOrWhiteSpace(staff.FullName) ? userId : staff.FullName,
            MaxOpenWorkOrders = capacity
        });
        team.UpdatedAt = DateTime.UtcNow;

        // Aynı anda iki ekibe eklenirse veritabanındaki "kurumda tek ekip" indeksi ikincisini düşürür
        await SaveAsync("Personel başka bir ekibe eklendi; listeyi yenileyin.");

        return await GetAsync(team.Id, actor);
    }

    public async Task<TeamResponseDto> UpdateMemberAsync(Guid teamId, string userId, UpdateTeamMemberDto dto, Actor actor)
    {
        var team = await GetEditableAsync(teamId, actor);
        var member = team.Members.FirstOrDefault(item => item.UserId == userId)
            ?? throw new KeyNotFoundException("Personel bu ekipte değil.");

        if (!Enum.TryParse<MemberStatus>(dto.Status, ignoreCase: true, out var status) || !Enum.IsDefined(status)
            || int.TryParse(dto.Status, out _))
        {
            throw new ArgumentException("Geçersiz durum; Available ya da Unavailable olmalıdır.");
        }

        var note = string.IsNullOrWhiteSpace(dto.StatusNote) ? null : dto.StatusNote.Trim();

        if (note?.Length > MaxNoteLength)
        {
            throw new ArgumentException($"Not en fazla {MaxNoteLength} karakter olabilir.");
        }

        member.MaxOpenWorkOrders = Capacity(dto.MaxOpenWorkOrders);
        member.Status = status;

        // Müsait olan kişinin "neden müsait değil" notu kalmasın
        member.StatusNote = status == MemberStatus.Available ? null : note;
        team.UpdatedAt = DateTime.UtcNow;

        await _repository.SaveChangesAsync();

        return await GetAsync(team.Id, actor);
    }

    // Kişinin üzerindeki açık iş emirleri ona kalır; yalnızca yeni iş atanırken ekip kuralları uygulanmaz
    public async Task<TeamResponseDto> RemoveMemberAsync(Guid teamId, string userId, Actor actor)
    {
        var team = await GetEditableAsync(teamId, actor);
        var member = team.Members.FirstOrDefault(item => item.UserId == userId)
            ?? throw new KeyNotFoundException("Personel bu ekipte değil.");

        if (team.LeaderUserId == userId)
        {
            team.LeaderUserId = null;
        }

        _repository.RemoveMember(member);
        team.UpdatedAt = DateTime.UtcNow;
        await _repository.SaveChangesAsync();

        return await GetAsync(team.Id, actor);
    }

    // Saha personelinin kendi ekibi (mobil). Ekip sorumlusu üyelerin doluluk ve müsaitliğini de görür
    public async Task<MyTeamDto> GetMineAsync(Actor actor)
    {
        var membership = await _repository.FindMemberAsync(actor.OrganizationId, actor.UserId)
            ?? throw new KeyNotFoundException("Bir ekipte değilsiniz.");
        var team = (await _repository.GetForUpdateAsync(membership.TeamId, actor.OrganizationId))!;
        var dto = (await ToDtosAsync(new List<FieldTeam> { team }, actor.OrganizationId, null)).Single();
        var isLeader = team.LeaderUserId == actor.UserId;
        var leaves = await _repository.GetLeavesAsync(actor.OrganizationId, new[] { actor.UserId }, DateTime.UtcNow);

        return new MyTeamDto
        {
            TeamId = team.Id,
            Name = team.Name,
            IsActive = team.IsActive,
            IsLeader = isLeader,
            LeaderName = team.Members.FirstOrDefault(member => member.UserId == team.LeaderUserId)?.Name,
            CategoryCodes = dto.CategoryCodes,
            WorkingHours = dto.WorkingHours,
            IsWorkingNow = dto.IsWorkingNow,
            Me = dto.Members.Single(member => member.UserId == actor.UserId),
            MyLeaves = leaves.Select(leave => ToDto(leave, membership.Name)).ToList(),
            TeamMates = dto.Members
                .Where(member => member.UserId != actor.UserId)
                .Select(member => new TeamMateDto { UserId = member.UserId, Name = member.Name, IsLeader = member.UserId == team.LeaderUserId })
                .ToList(),
            Members = isLeader ? dto.Members : null,
            UnassignedWorkOrders = dto.UnassignedWorkOrders
        };
    }

    // Birim: kendi ekiplerindeki kişilerin süren ve gelecek izinleri. Kurum yöneticisi: kurumun tamamı
    public async Task<List<LeaveDto>> ListLeavesAsync(Actor actor)
    {
        var members = (await _repository.ListAsync(actor.OrganizationId, actor.IsDepartment ? actor.DepartmentId : null))
            .SelectMany(team => team.Members)
            .ToList();
        var names = members.ToDictionary(member => member.UserId, member => member.Name);
        var leaves = await _repository.GetLeavesAsync(actor.OrganizationId, names.Keys.ToList(), DateTime.UtcNow);

        return leaves.Select(leave => ToDto(leave, names.GetValueOrDefault(leave.UserId))).ToList();
    }

    // İzni kişinin ekibinin birimi girer; çakışan izin girilemez
    public async Task<LeaveDto> CreateLeaveAsync(CreateLeaveDto dto, Actor actor)
    {
        EnsureDepartment(actor);

        var member = await GetOwnMemberAsync(dto.UserId?.Trim() ?? "", actor);
        var startsAt = dto.StartsAt.ToUniversalTime();
        var endsAt = dto.EndsAt.ToUniversalTime();
        var reason = string.IsNullOrWhiteSpace(dto.Reason) ? null : dto.Reason.Trim();

        if (endsAt <= startsAt)
        {
            throw new ArgumentException("İznin bitişi başlangıcından sonra olmalıdır.");
        }

        if (endsAt - startsAt > MaxLeaveLength)
        {
            throw new ArgumentException("İzin en fazla bir yıl olabilir.");
        }

        if (endsAt <= DateTime.UtcNow)
        {
            throw new ArgumentException("Geçmişte kalmış izin girilemez.");
        }

        if (reason?.Length > MaxNoteLength)
        {
            throw new ArgumentException($"Neden en fazla {MaxNoteLength} karakter olabilir.");
        }

        var existing = await _repository.GetLeavesAsync(actor.OrganizationId, new[] { member.UserId }, DateTime.UtcNow);
        var overlapping = existing.FirstOrDefault(leave => StaffAvailability.Overlaps(leave, startsAt, endsAt));

        if (overlapping != null)
        {
            throw new InvalidOperationException(
                $"Bu tarihlerde zaten izin var ({overlapping.StartsAt:dd.MM.yyyy} – {overlapping.EndsAt:dd.MM.yyyy}).");
        }

        var leave = new StaffLeave
        {
            OrganizationId = actor.OrganizationId,
            UserId = member.UserId,
            StartsAt = startsAt,
            EndsAt = endsAt,
            Reason = reason,
            CreatedByUserId = actor.UserId
        };

        _repository.AddLeave(leave);
        await _repository.SaveChangesAsync();

        return ToDto(leave, member.Name);
    }

    public async Task DeleteLeaveAsync(Guid leaveId, Actor actor)
    {
        EnsureDepartment(actor);

        var leave = await _repository.GetLeaveForUpdateAsync(leaveId, actor.OrganizationId)
            ?? throw new KeyNotFoundException("İzin bulunamadı.");

        // Başka birimin personelinin izni bu birime "bulunamadı" sayılır
        await GetOwnMemberAsync(leave.UserId, actor, "İzin bulunamadı.");

        _repository.RemoveLeave(leave);
        await _repository.SaveChangesAsync();
    }

    // Üyeler: açık iş sayısı, süren izin, iş alabilir mi. Ekip: toplam doluluk ve kapasite
    private async Task<List<TeamResponseDto>> ToDtosAsync(List<FieldTeam> teams, Guid organizationId, string? categoryCode)
    {
        var now = DateTime.UtcNow;
        var userIds = teams.SelectMany(team => team.Members).Select(member => member.UserId).ToList();
        var open = await _repository.CountOpenWorkOrdersAsync(organizationId, userIds);
        var leaves = await _repository.GetLeavesAsync(organizationId, userIds, now);
        var teamCounts = await _repository.CountOpenByTeamAsync(organizationId, teams.Select(team => team.Id).ToList());

        return teams.Select(team =>
        {
            var members = team.Members
                .OrderBy(member => member.UserId != team.LeaderUserId)
                .ThenBy(member => member.Name)
                .Select(member =>
                {
                    member.Team = team;
                    var count = open.GetValueOrDefault(member.UserId);
                    var reason = StaffAvailability.WhyCannotTakeWork(member, member.UserId, leaves, count, now);
                    var leave = StaffAvailability.CurrentLeave(member.UserId, leaves, now);

                    return new TeamMemberDto
                    {
                        UserId = member.UserId,
                        Name = member.Name,
                        MaxOpenWorkOrders = member.MaxOpenWorkOrders,
                        OpenWorkOrders = count,
                        Status = member.Status.ToString(),
                        StatusNote = member.StatusNote,
                        CanTakeWork = reason == null,
                        UnavailableReason = reason,
                        CurrentLeave = leave == null ? null : ToDto(leave, member.Name)
                    };
                })
                .ToList();

            var counts = teamCounts.GetValueOrDefault(team.Id);
            var capacity = members.Sum(member => member.MaxOpenWorkOrders);
            var teamReason = !team.IsActive ? "Ekip pasif."
                : members.Count == 0 ? "Ekipte üye yok."
                : counts.Open >= capacity ? $"Kapasitesi dolu ({counts.Open}/{capacity} açık iş)."
                : null;

            return new TeamResponseDto
            {
                Id = team.Id,
                DepartmentId = team.DepartmentId,
                Name = team.Name,
                LeaderUserId = team.LeaderUserId,
                IsActive = team.IsActive,
                CategoryCodes = team.Skills.Select(skill => skill.CategoryCode).OrderBy(code => code).ToList(),
                MatchesCategory = categoryCode == null ? null : team.Skills.Any(skill => skill.CategoryCode == categoryCode),
                WorkingHours = HoursDto(team),
                IsWorkingNow = StaffAvailability.IsWorkingTime(team, now),
                OpenWorkOrders = counts.Open,
                UnassignedWorkOrders = counts.Unassigned,
                Capacity = capacity,
                AvailableMembers = members.Count(member => member.CanTakeWork),
                CanTakeWork = teamReason == null,
                UnavailableReason = teamReason,
                Members = members,
                CreatedAt = team.CreatedAt
            };
        }).ToList();
    }

    private async Task<FieldTeam> GetVisibleAsync(Guid teamId, Actor actor)
    {
        var team = await _repository.GetForUpdateAsync(teamId, actor.OrganizationId);

        if (team == null || (actor.IsDepartment && team.DepartmentId != actor.DepartmentId))
        {
            throw new KeyNotFoundException("Ekip bulunamadı.");
        }

        return team;
    }

    // Kurum yöneticisi ekipleri yalnızca izler; birim yalnızca kendi ekibini değiştirir
    private async Task<FieldTeam> GetEditableAsync(Guid teamId, Actor actor)
    {
        EnsureDepartment(actor);

        return await GetVisibleAsync(teamId, actor);
    }

    // Kişi bu birimin bir ekibinde mi
    private async Task<TeamMember> GetOwnMemberAsync(string userId, Actor actor, string notFound = "Personel biriminizin bir ekibinde değil.")
    {
        var member = userId.Length == 0 ? null : await _repository.FindMemberAsync(actor.OrganizationId, userId);

        if (member == null || member.Team.DepartmentId != actor.DepartmentId)
        {
            throw new KeyNotFoundException(notFound);
        }

        return member;
    }

    // Uzmanlık birimin kategorilerinden olmalı (InstitutionService)
    private async Task<List<string>> CategoriesAsync(List<string>? codes, Actor actor, string authorizationHeader)
    {
        var requested = (codes ?? new List<string>())
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code.Trim())
            .Distinct()
            .ToList();

        if (requested.Count == 0)
        {
            return requested;
        }

        var department = (await _institutionClient.GetOwnDepartmentsAsync(authorizationHeader))
            .FirstOrDefault(item => item.Id == actor.DepartmentId)
            ?? throw new UnauthorizedAccessException("Birim bu kuruma ait değil.");
        var outside = requested.Where(code => !department.CategoryCodes.Contains(code)).ToList();

        if (outside.Count > 0)
        {
            throw new ArgumentException($"Bu kategoriler biriminize ait değil: {string.Join(", ", outside)}.");
        }

        return requested;
    }

    // Veritabanındaki tekil indeks son güvence; burada büyük/küçük harf farkı da yakalanır ("asfalt ekibi 1")
    private async Task EnsureUniqueNameAsync(string name, Guid? exceptTeamId, Actor actor)
    {
        var teams = await _repository.ListAsync(actor.OrganizationId, actor.DepartmentId);

        if (teams.Any(team => team.Id != exceptTeamId && string.Equals(team.Name, name, StringComparison.CurrentCultureIgnoreCase)))
        {
            throw new InvalidOperationException($"Biriminizde \"{name}\" adlı bir ekip zaten var.");
        }
    }

    private static void ApplyWorkingHours(FieldTeam team, WorkingHoursDto hours)
    {
        var days = hours.Days.Distinct().ToList();

        if (days.Count == 0 || days.Any(day => day < 1 || day > 7))
        {
            throw new ArgumentException("Çalışma günleri 1 (Pazartesi) ile 7 (Pazar) arasında olmalı ve en az bir gün seçilmelidir.");
        }

        if (!TimeOnly.TryParseExact(hours.StartsAt, "HH:mm", out var startsAt)
            || !TimeOnly.TryParseExact(hours.EndsAt, "HH:mm", out var endsAt))
        {
            throw new ArgumentException("Çalışma saati SS:dd biçiminde olmalıdır (örnek 08:00).");
        }

        if (startsAt == endsAt)
        {
            throw new ArgumentException("Mesai başlangıcı ve bitişi aynı olamaz.");
        }

        team.WorkDays = days.Aggregate(0, (mask, day) => mask | (1 << (day - 1)));
        team.WorkStartsAt = startsAt;
        team.WorkEndsAt = endsAt;
    }

    private static WorkingHoursDto HoursDto(FieldTeam team) => new()
    {
        Days = Enumerable.Range(1, 7).Where(day => (team.WorkDays & (1 << (day - 1))) != 0).ToList(),
        StartsAt = team.WorkStartsAt.ToString("HH:mm"),
        EndsAt = team.WorkEndsAt.ToString("HH:mm")
    };

    private async Task SaveAsync(string conflictMessage)
    {
        try
        {
            await _repository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new InvalidOperationException(conflictMessage);
        }
    }

    private static void EnsureDepartment(Actor actor)
    {
        if (!actor.IsDepartment)
        {
            throw new UnauthorizedAccessException("Ekipleri yalnızca birim hesabı yönetir; kurum hesabı izler.");
        }
    }

    private static string Name(string? value)
    {
        var name = value?.Trim() ?? "";

        if (name.Length == 0 || name.Length > MaxNameLength)
        {
            throw new ArgumentException($"Ekip adı 1 ile {MaxNameLength} karakter arasında olmalıdır.");
        }

        return name;
    }

    private static int Capacity(int value)
    {
        if (value < 1 || value > MaxCapacity)
        {
            throw new ArgumentException($"Kapasite 1 ile {MaxCapacity} arasında olmalıdır.");
        }

        return value;
    }

    private static LeaveDto ToDto(StaffLeave leave, string? name) => new()
    {
        Id = leave.Id,
        UserId = leave.UserId,
        Name = name,
        StartsAt = leave.StartsAt,
        EndsAt = leave.EndsAt,
        Reason = leave.Reason
    };
}
