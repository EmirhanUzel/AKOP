using System.ComponentModel.DataAnnotations;

using ReportService.Constants;

namespace ReportService.DTOs;

public class CreateInfoRequestDto
{
    // Örnek: "Çukurun yakından ve ölçek için yanında bir nesneyle fotoğrafını ekler misiniz?"
    [Required]
    public string Question { get; set; } = "";
}

public class AnswerInfoRequestDto
{
    [Required]
    public string Answer { get; set; } = "";

    // İsteğe bağlı, en fazla 3 fotoğraf; ihbarın fotoğraflarına eklenir
    public List<IFormFile> Files { get; set; } = new();
}

public class InfoRequestDto
{
    public Guid Id { get; set; }
    public Guid ReportId { get; set; }
    public string Question { get; set; } = "";

    // Talebi yapan kurum, örnek: "Çankaya Belediyesi"
    public string OrganizationName { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    // Open: vatandaşın yanıtı bekleniyor; Answered: yanıtlandı
    public string Status { get; set; } = "";
    public string? Answer { get; set; }
    public DateTime? AnsweredAt { get; set; }

    // Yanıtla gelen fotoğraflar; vatandaşa kendi ucu, kuruma havuz ucu (göreli adres)
    public List<string> AnswerImageUrls { get; set; } = new();
}
