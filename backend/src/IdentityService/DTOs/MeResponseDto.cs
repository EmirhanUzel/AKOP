
namespace IdentityService.DTOs;

public class MeResponseDto
{

    public string Email { get; set; } = "";

    public string FirstName {get; set;} = "";

    public string LastName {get; set;} = "";

    public string Role {get; set;} = "";

    // Kurum ve birim hesaplarında dolu; vatandaşta null
    public Guid? InstitutionId { get; set; }

    public Guid? DepartmentId { get; set; }


}