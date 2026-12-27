using System.ComponentModel.DataAnnotations;

namespace IdentityService.DTOs;

// Kurum yöneticisinin kendi biriminden birine hesap açması
public class CreateDepartmentManagerDto
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";

    [Required]
    public string FirstName { get; set; } = "";

    [Required]
    public string LastName { get; set; } = "";

    [Required]
    public Guid DepartmentId { get; set; }
}
