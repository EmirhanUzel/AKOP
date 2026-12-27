namespace IdentityService.DTOs;

// Kurumun saha personeli; iş emrine atanacak kişi listesi
public class FieldStaffDto
{
    public string Id { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string FullName => $"{FirstName} {LastName}".Trim();
}
