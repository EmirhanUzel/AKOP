using Microsoft.AspNetCore.Identity;

namespace IdentityService.Models;


public class AppUser : IdentityUser
{
    public string FirstName { get; set; } = "";
    
    public string LastName { get; set; } = "";
    

    public DateTime CreatedAt {get; set;} = DateTime.UtcNow;

    public Guid? InstitutionId { get; set; }

    // Birim hesabıysa kurumun hangi birimi (InstitutionService'teki Department.Id); diğer hesaplarda null
    public Guid? DepartmentId { get; set; }

}