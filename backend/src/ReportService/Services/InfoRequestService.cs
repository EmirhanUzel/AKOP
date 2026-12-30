using ReportService.Clients;
using Microsoft.EntityFrameworkCore;

using ReportService.Constants;
using ReportService.DTOs;
using ReportService.Geocoding;
using ReportService.Models;
using ReportService.Repositories;
using ReportService.Storage;

namespace ReportService.Services;

// Kurum vatandaştan ek bilgi ister, vatandaş metin ve isteğe bağlı fotoğrafla yanıtlar.
// İhbarın durumu (Onay bekleyen / Devam eden) değişmez; açık talep ayrı bir bilgi olarak gösterilir
public class InfoRequestService : IInfoRequestService
{
    private const string OpenRequestExists = "Bu ihbar için vatandaşın yanıtını bekleyen bir ek bilgi talebi zaten var.";

    private readonly IRoutingClient _routingClient;
    private readonly IReportRepository _reportRepository;
    private readonly IFileStorage _fileStorage;
    private readonly ILogger<InfoRequestService> _logger;

    public InfoRequestService(
        IReportRepository reportRepository,
        IFileStorage fileStorage,
        IRoutingClient routingClient,
        ILogger<InfoRequestService> logger)
    {
        _reportRepository = reportRepository;
        _routingClient = routingClient;
        _fileStorage = fileStorage;
        _logger = logger;
    }

    public async Task<InfoRequestDto> RequestAsync(Guid reportId, string question, Reviewer reviewer)
    {
        var report = await GetInCityAsync(reportId, reviewer);
        question = question.Trim();

        if (question.Length < InfoRequestLimits.QuestionMinLength || question.Length > InfoRequestLimits.QuestionMaxLength)
        {
            throw new ArgumentException(
                $"Soru {InfoRequestLimits.QuestionMinLength} ile {InfoRequestLimits.QuestionMaxLength} karakter arasında olmalıdır.");
        }

        if (report.Status == ReportStatus.Resolved)
        {
            throw new InvalidOperationException("Çözülmüş ihbar için ek bilgi istenemez.");
        }

        // Ek bilgiyi ihbarın birimi ister; kurum hesabı yalnızca okur
        await DepartmentAccess.EnsureActiveAsync(_routingClient, report.DuplicateOfReportId ?? report.Id, reviewer);

        if (await _reportRepository.HasOpenInfoRequestAsync(report.Id))
        {
            throw new InvalidOperationException(OpenRequestExists);
        }

        var infoRequest = new ReportInfoRequest
        {
            ReportId = report.Id,
            Question = question,
            RequestedByUserId = reviewer.UserId,
            OrganizationId = reviewer.OrganizationId,
            OrganizationName = reviewer.OrganizationName
        };

        _reportRepository.AddInfoRequest(infoRequest);

        try
        {
            await _reportRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // İki kurum aynı anda istediyse veritabanındaki tek açık talep kuralı ikincisini durdurur
            throw new InvalidOperationException(OpenRequestExists);
        }

        _logger.LogInformation(
            "İhbar {ReportId} için ek bilgi istendi; kurum {OrganizationId}", report.Id, reviewer.OrganizationId);

        return InfoRequestUrls.ToDto(infoRequest, Array.Empty<ReportImage>(), InfoRequestUrls.Organization);
    }

    public async Task<List<InfoRequestDto>> GetForOrganizationAsync(Guid reportId, Reviewer reviewer)
    {
        var report = await GetInCityAsync(reportId, reviewer);
        var infoRequests = await _reportRepository.GetInfoRequestsAsync(new[] { report.Id });
        var images = await _reportRepository.GetInfoRequestImagesAsync(infoRequests.Select(item => item.Id).ToList());

        return infoRequests
            .Select(item => InfoRequestUrls.ToDto(item, images, InfoRequestUrls.Organization))
            .ToList();
    }

    public async Task<InfoRequestDto> AnswerAsync(Guid reportId, Guid infoRequestId, string citizenId, AnswerInfoRequestDto dto)
    {
        var report = await _reportRepository.GetByIdAsync(reportId);

        // Başkasının ihbarı da 404: ihbarın var olduğu bilgisi sızmaz
        if (report == null || report.CitizenId != citizenId)
        {
            throw new KeyNotFoundException("İhbar bulunamadı.");
        }

        var infoRequest = await _reportRepository.GetInfoRequestForUpdateAsync(reportId, infoRequestId)
            ?? throw new KeyNotFoundException("Ek bilgi talebi bulunamadı.");

        if (infoRequest.AnsweredAt != null)
        {
            throw new InvalidOperationException("Bu talep zaten yanıtlandı.");
        }

        var answer = dto.Answer.Trim();

        if (answer.Length < InfoRequestLimits.AnswerMinLength || answer.Length > InfoRequestLimits.AnswerMaxLength)
        {
            throw new ArgumentException(
                $"Yanıt {InfoRequestLimits.AnswerMinLength} ile {InfoRequestLimits.AnswerMaxLength} karakter arasında olmalıdır.");
        }

        var formats = await ReportImageValidator.ValidateAsync(dto.Files, 0, InfoRequestLimits.MaxImageCount);
        var images = new List<ReportImage>();
        var savedKeys = new List<string>();

        try
        {
            for (var i = 0; i < dto.Files.Count; i++)
            {
                var key = $"reports/{report.Id}/{Guid.NewGuid()}{formats[i].Extension}";

                await using (var stream = dto.Files[i].OpenReadStream())
                {
                    await _fileStorage.SaveAsync(key, stream);
                }

                savedKeys.Add(key);

                // Yanıt fotoğrafı yakın çekim ya da farklı açı olabilir; benzer ihbar karşılaştırmasına katılmaz (Embedding null)
                var image = new ReportImage
                {
                    ReportId = report.Id,
                    InfoRequestId = infoRequest.Id,
                    StorageKey = key,
                    ContentType = formats[i].ContentType,
                    SizeBytes = dto.Files[i].Length
                };

                images.Add(image);
                _reportRepository.AddImage(image);
            }

            infoRequest.Answer = answer;
            infoRequest.AnsweredAt = DateTime.UtcNow;

            await _reportRepository.SaveChangesAsync();
        }
        catch
        {
            foreach (var key in savedKeys)
            {
                await _fileStorage.DeleteAsync(key);
            }

            throw;
        }

        return InfoRequestUrls.ToDto(infoRequest, images, InfoRequestUrls.Citizen);
    }

    // Kurum yalnızca kendi ilindeki ihbarlara dokunur; başka ildeki ihbar da "bulunamadı" sayılır
    private async Task<Report> GetInCityAsync(Guid reportId, Reviewer reviewer)
    {
        var report = await _reportRepository.GetByIdAsync(reportId);

        if (report == null || PlaceName.Normalize(report.City) != PlaceName.Normalize(reviewer.City))
        {
            throw new KeyNotFoundException("İhbar bulunamadı.");
        }

        return report;
    }
}
