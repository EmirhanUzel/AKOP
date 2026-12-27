namespace InstitutionService.DTOs;

// Not ekleme ve düzenleme gövdesi
public class SaveMapNoteDto
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string Text { get; set; } = "";
}
