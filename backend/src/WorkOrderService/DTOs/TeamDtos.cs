namespace WorkOrderService.DTOs;

// Çalışma saati (Türkiye saati). Günler ISO numarasıyla: 1 Pazartesi … 7 Pazar. Saat "HH:mm".
// Bitiş başlangıçtan önceyse gece vardiyası (22:00–06:00)
public class WorkingHoursDto
{
    public List<int> Days { get; set; } = new();
    public string StartsAt { get; set; } = "";
    public string EndsAt { get; set; } = "";
}

public class CreateTeamDto
{
    public string Name { get; set; } = "";

    // Verilmezse hafta içi 08:00–17:00
    public WorkingHoursDto? WorkingHours { get; set; }

    // Uzmanlık: birimin kategorilerinden (GET /api/Organizations/me/departments)
    public List<string> CategoryCodes { get; set; } = new();
}

// Tam güncelleme: gönderilmeyen alan boşalır (uzmanlık listesi dahil)
public class UpdateTeamDto
{
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;

    // Ekibin üyelerinden biri; null lideri kaldırır
    public string? LeaderUserId { get; set; }

    public List<string> CategoryCodes { get; set; } = new();

    // Verilmezse değişmez
    public WorkingHoursDto? WorkingHours { get; set; }
}

public class AddTeamMemberDto
{
    // Kurumun saha personeli (GET /api/Users/my-institution/field-staff); ad sunucuda oradan alınır
    public string UserId { get; set; } = "";
    public int? MaxOpenWorkOrders { get; set; }
}

public class UpdateTeamMemberDto
{
    public int MaxOpenWorkOrders { get; set; }

    // Available ya da Unavailable
    public string Status { get; set; } = "Available";
    public string? StatusNote { get; set; }
}

public class CreateLeaveDto
{
    public string UserId { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public string? Reason { get; set; }
}

public class TeamResponseDto
{
    public Guid Id { get; set; }
    public Guid DepartmentId { get; set; }
    public string Name { get; set; } = "";
    public string? LeaderUserId { get; set; }
    public bool IsActive { get; set; }
    public List<string> CategoryCodes { get; set; } = new();

    // ?categoryCode= ile istendiyse: ekip bu kategoriye bakıyor mu
    public bool? MatchesCategory { get; set; }

    public WorkingHoursDto WorkingHours { get; set; } = new();

    // Şu an mesai saatinde mi; mesai dışı ekibe iş yine atanabilir
    public bool IsWorkingNow { get; set; }

    // Ekibe atanmış açık iş emri, bunlardan henüz kimseye verilmemiş olanlar ve üyelerin toplam kapasitesi
    public int OpenWorkOrders { get; set; }
    public int UnassignedWorkOrders { get; set; }
    public int Capacity { get; set; }

    // Şu an iş alabilecek üye sayısı
    public int AvailableMembers { get; set; }

    // Ekip yeni iş alabilir mi; alamıyorsa nedeni (pasif, üye yok, kapasite dolu)
    public bool CanTakeWork { get; set; }
    public string? UnavailableReason { get; set; }

    public List<TeamMemberDto> Members { get; set; } = new();
    public DateTime CreatedAt { get; set; }
}

public class TeamMemberDto
{
    public string UserId { get; set; } = "";
    public string Name { get; set; } = "";
    public int MaxOpenWorkOrders { get; set; }
    public int OpenWorkOrders { get; set; }
    public string Status { get; set; } = "";
    public string? StatusNote { get; set; }

    // Şu an yeni iş alabilir mi; alamıyorsa nedeni (pasif ekip, müsait değil, izinli, kapasite dolu)
    public bool CanTakeWork { get; set; }
    public string? UnavailableReason { get; set; }

    public LeaveDto? CurrentLeave { get; set; }
}

// GET /api/Teams/me: saha personelinin mobilde gördüğü kendi ekibi
public class MyTeamDto
{
    public Guid TeamId { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
    public bool IsLeader { get; set; }
    public string? LeaderName { get; set; }
    public List<string> CategoryCodes { get; set; } = new();
    public WorkingHoursDto WorkingHours { get; set; } = new();
    public bool IsWorkingNow { get; set; }

    // Kendi durumu: kapasite, açık iş, iş alabilir mi, süren izin
    public TeamMemberDto Me { get; set; } = new();

    // Süren ve gelecek izinleri
    public List<LeaveDto> MyLeaves { get; set; } = new();

    // Ekip arkadaşları: herkese yalnızca ad; ekip sorumlusuna doluluk ve müsaitlik de (TeamMemberDto)
    public List<TeamMateDto> TeamMates { get; set; } = new();
    public List<TeamMemberDto>? Members { get; set; }

    // Ekibe gelip henüz kimseye verilmemiş işler; ekip sorumlusu dağıtır
    public int UnassignedWorkOrders { get; set; }
}

public class TeamMateDto
{
    public string UserId { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsLeader { get; set; }
}

public class LeaveDto
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = "";
    public string? Name { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public string? Reason { get; set; }
}
