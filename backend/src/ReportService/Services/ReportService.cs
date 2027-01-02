using System.Text.Json;

using NetTopologySuite.Geometries;

using ReportService.Classification;
using ReportService.Clients;
using ReportService.Constants;
using ReportService.Repositories;
using ReportService.Models;
using ReportService.DTOs;
using ReportService.Geocoding;
using ReportService.Priority;
using ReportService.Storage;

namespace ReportService.Services;

public class ReportService : IReportService
{
    private readonly IReportRepository _reportRepository;
    private readonly IFileStorage _fileStorage;
    private readonly ICategoryClassifier _classifier;
    private readonly IReverseGeocoder _geocoder;
    private readonly IRoutingClient _routingClient;
    private readonly ILogger<ReportService> _logger;
    private readonly double _sameSubcategoryMeters;
    private readonly double _missingSubcategoryMeters;
    private readonly double _visualMatchSimilarity;
    private readonly double _visualMismatchSimilarity;

    public ReportService(
        IReportRepository reportRepository,
        IFileStorage fileStorage,
        ICategoryClassifier classifier,
        IReverseGeocoder geocoder,
        IRoutingClient routingClient,
        IConfiguration configuration,
        ILogger<ReportService> logger)
    {
        _reportRepository = reportRepository;
        _fileStorage = fileStorage;
        _classifier = classifier;
        _geocoder = geocoder;
        _routingClient = routingClient;
        _logger = logger;
        _sameSubcategoryMeters = configuration.GetValue("DuplicateDetection:SameSubcategoryMeters", 30.0);
        _missingSubcategoryMeters = configuration.GetValue("DuplicateDetection:MissingSubcategoryMeters", 15.0);
        _visualMatchSimilarity = configuration.GetValue("DuplicateDetection:VisualMatchSimilarity", 0.90);
        _visualMismatchSimilarity = configuration.GetValue("DuplicateDetection:VisualMismatchSimilarity", 0.60);
    }

    public async Task<ReportResponseDto> CreateAsync(CreateReportDto dto, string citizenId)
    {
        var title = string.IsNullOrWhiteSpace(dto.Title)
            ? null
            : dto.Title.Trim();
        var categoryCode = string.IsNullOrWhiteSpace(dto.CategoryCode)
            ? null
            : dto.CategoryCode.Trim();

        if (categoryCode != null && !ReportCategories.All.Contains(categoryCode))
        {
            throw new ArgumentException("Geçersiz kategori kodu.");
        }

        var subcategoryCode = string.IsNullOrWhiteSpace(dto.SubcategoryCode)
            ? null
            : dto.SubcategoryCode.Trim();

        if (subcategoryCode != null)
        {
            if (categoryCode == null)
            {
                throw new ArgumentException("Alt kategori seçmek için önce kategori seçilmelidir.");
            }

            if (!ReportCategories.IsSubcategoryOf(categoryCode, subcategoryCode))
            {
                throw new ArgumentException("Alt kategori seçilen kategoriye ait değil.");
            }
        }

        var locationDescription = string.IsNullOrWhiteSpace(dto.LocationDescription)
            ? null
            : dto.LocationDescription.Trim();

        var answers = ValidateAnswers(dto.Answers, categoryCode);

        var formats = await ReportImageValidator.ValidateAsync(
            dto.Files, ReportImageLimits.MinCount, ReportImageLimits.MaxCount);

        var report = new Report
        {
            CitizenId = citizenId,
            Title = title,
            Description = dto.Description.Trim(),
            CategoryCode = categoryCode,
            SubcategoryCode = subcategoryCode,
            Latitude = dto.Latitude!.Value,
            Longitude = dto.Longitude!.Value,
            Location = ToPoint(dto.Latitude.Value, dto.Longitude.Value),
            LocationDescription = locationDescription,
            Answers = answers == null ? null : JsonSerializer.Serialize(answers)
        };

        // İlçeyi istemci göndermez; sunucu koordinattan bulur. Bulunamazsa ihbar il/ilçesiz kaydedilir
        var place = await _geocoder.ReverseAsync(report.Latitude, report.Longitude);
        report.City = place?.City;
        report.District = place?.District;

        // İhbar her durumda kaydedilir; benzer bir ihbar varsa yalnızca ona bağlanır
        var embeddings = dto.Files.Select(EmbedOrNull).ToList();
        var duplicate = await FindDuplicateAsync(report.Location, categoryCode, subcategoryCode, embeddings);
        report.DuplicateOfReportId = duplicate?.Root.Id;

        var savedKeys = new List<string>();

        try
        {
            for (var i = 0; i < dto.Files.Count; i++)
            {
                var file = dto.Files[i];
                var format = formats[i];
                var key = $"reports/{report.Id}/{Guid.NewGuid()}{format.Extension}";

                await using (var stream = file.OpenReadStream())
                {
                    await _fileStorage.SaveAsync(key, stream);
                }

                savedKeys.Add(key);

                report.Images.Add(new ReportImage
                {
                    StorageKey = key,
                    ContentType = format.ContentType,
                    SizeBytes = file.Length,
                    Embedding = embeddings[i]
                });
            }

            await _reportRepository.AddAsync(report);
        }
        catch
        {
            // Kayıt tamamlanamadıysa diske yazılan dosyalar sahipsiz kalmasın
            foreach (var key in savedKeys)
            {
                await _fileStorage.DeleteAsync(key);
            }

            throw;
        }

        var response = MapToResponse(report);

        if (duplicate != null)
        {
            response.DuplicateOf = new DuplicateOfDto
            {
                Id = duplicate.Root.Id,
                Title = CategoryTitle(duplicate.Root.CategoryCode, duplicate.Root.SubcategoryCode),
                LocationText = $"Yaklaşık {Math.Round(duplicate.DistanceMeters)} m uzakta",
                // Ana ihbarla ona bağlı ihbarları bildiren farklı kişi sayısı; yeni ihbar artık bunların içinde
                ReportCount = (await _reportRepository.CountReportersAsync(new[] { duplicate.Root.Id }))
                    .GetValueOrDefault(duplicate.Root.Id, 1)
            };
            response.ReportCount = response.DuplicateOf.ReportCount;
            response.Status = DisplayedStatus(report.Status, duplicate.Root.Status).ToString();

            // Bağlı ihbar yönlendirilmez: süreç ana ihbar üzerinden ilerler
            response.Routing = (await GetRoutingsAsync(new[] { duplicate.Root.Id })).GetValueOrDefault(duplicate.Root.Id);
        }
        else
        {
            response.Routing = await RouteAsync(report);
        }

        return response;
    }

    // Yönlendirme ihbarı bozmaz: RoutingService'e ulaşılamazsa ihbar kayıtlı kalır, routing null döner.
    // shortcut: kendiliğinden yeniden denenmez; /internal/routes idempotent olduğu için elle yeniden çağrılabilir
    private async Task<RoutingDto?> RouteAsync(Report report)
    {
        try
        {
            return await _routingClient.RouteAsync(report.Id, report.CategoryCode, report.City, report.District);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(exception, "İhbar {ReportId} kaydedildi ama yönlendirilemedi.", report.Id);
            return null;
        }
    }

    private async Task<Dictionary<Guid, RoutingDto>> GetRoutingsAsync(IReadOnlyCollection<Guid> reportIds)
    {
        try
        {
            return await _routingClient.GetSummariesAsync(reportIds);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(exception, "Yönlendirme bilgisi alınamadı; ihbarlar routing alanı olmadan dönüyor.");
            return new Dictionary<Guid, RoutingDto>();
        }
    }

    private record DuplicateMatch(Report Root, double DistanceMeters, double? Similarity);

    // Fotoğrafın CLIP vektörü; model yoksa ya da fotoğraf çözülemezse null (benzer ihbar tespiti yalnızca konumla çalışır)
    private float[]? EmbedOrNull(IFormFile file)
    {
        if (!_classifier.SupportsEmbedding)
        {
            return null;
        }

        try
        {
            using var stream = file.OpenReadStream();
            return _classifier.Embed(stream);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            _logger.LogWarning(exception, "Fotoğraf vektörü hesaplanamadı; benzer ihbar tespiti bu fotoğrafsız yapılacak.");
            return null;
        }
    }

    // Mükerrer: aynı kategoride, yakında, çözülmemiş bir ihbar varsa yeni ihbar onun ana ihbarına bağlanır.
    // Alt kategori isteğe bağlı olduğu için engel değil ipucu: ikisinde de aynıysa 30 m, biri boşsa 15 m, farklıysa bağlanmaz.
    // Görsel benzerlik yardımcı sinyal: CLIP sahnenin türünü tanır, "tam olarak o çukur" demez (farklı iki ağaç 0,84 çıkabiliyor).
    // Bu yüzden tek başına bağlamaz; çok benzerse (≥ 0,90) mesafeyi 30 m'ye açar, hiç benzemiyorsa (< 0,60) bağlamayı engeller
    private async Task<DuplicateMatch?> FindDuplicateAsync(
        Point location,
        string? categoryCode,
        string? subcategoryCode,
        IReadOnlyList<float[]?> embeddings)
    {
        if (categoryCode == null)
        {
            return null;
        }

        var nearby = await _reportRepository.GetNearbyOpenAsync(location, _sameSubcategoryMeters, categoryCode, 10);

        foreach (var candidate in nearby)
        {
            // Zincir oluşmasın: aday başka bir ihbara bağlıysa onun ana ihbarı kullanılır
            var root = candidate.Report.DuplicateOfReportId == null
                ? candidate.Report
                : await _reportRepository.GetByIdAsync(candidate.Report.DuplicateOfReportId.Value);

            if (root == null || root.Status == ReportStatus.Resolved)
            {
                continue;
            }

            var maxMeters = LinkRadius(subcategoryCode, root.SubcategoryCode);

            if (maxMeters == null)
            {
                continue;
            }

            var similarity = MaxSimilarity(embeddings, await _reportRepository.GetGroupEmbeddingsAsync(root.Id));

            if (similarity < _visualMismatchSimilarity)
            {
                continue;
            }

            if (similarity >= _visualMatchSimilarity)
            {
                maxMeters = _sameSubcategoryMeters;
            }

            // Mesafe ana ihbara ölçülür; yoksa bağlı ihbarlar üzerinden grup sokak boyunca uzayabilir
            var distance = DistanceMeters(location, root.Location);

            if (distance <= maxMeters)
            {
                _logger.LogInformation(
                    "İhbar {RootId} ihbarına bağlanıyor: {Distance:F0} m, görsel benzerlik {Similarity}",
                    root.Id, distance, similarity?.ToString("F2") ?? "yok");

                return new DuplicateMatch(root, distance, similarity);
            }
        }

        return null;
    }

    // İki ihbarın fotoğrafları arasındaki en yüksek benzerlik; vektörler normalize olduğu için iç çarpım = kosinüs benzerliği.
    // Taraflardan birinde vektör yoksa null: karar yalnızca konumla verilir
    internal static double? MaxSimilarity(IReadOnlyList<float[]?> ours, IReadOnlyList<float[]> theirs)
    {
        double? best = null;

        foreach (var a in ours.OfType<float[]>())
        {
            foreach (var b in theirs.Where(b => b.Length == a.Length))
            {
                var dot = 0.0;

                for (var i = 0; i < a.Length; i++)
                {
                    dot += a[i] * b[i];
                }

                best = best == null ? dot : Math.Max(best.Value, dot);
            }
        }

        return best;
    }

    // Bağlama için en fazla mesafe; null: alt kategoriler farklı, bağlanmaz
    private double? LinkRadius(string? subcategoryCode, string? rootSubcategoryCode)
    {
        if (subcategoryCode == null || rootSubcategoryCode == null)
        {
            return _missingSubcategoryMeters;
        }

        return subcategoryCode == rootSubcategoryCode
            ? _sameSubcategoryMeters
            : null;
    }

    // İki GPS noktası arası metre (haversine); bellekteki iki nokta için, veritabanı sorgusu gerekmez
    internal static double DistanceMeters(Point a, Point b)
    {
        const double earthRadius = 6371000;
        double ToRadians(double degrees) => degrees * Math.PI / 180;

        var dLat = ToRadians(b.Y - a.Y);
        var dLon = ToRadians(b.X - a.X);
        var h = Math.Pow(Math.Sin(dLat / 2), 2)
            + Math.Cos(ToRadians(a.Y)) * Math.Cos(ToRadians(b.Y)) * Math.Pow(Math.Sin(dLon / 2), 2);

        return 2 * earthRadius * Math.Asin(Math.Sqrt(h));
    }

    private static string CategoryTitle(string? categoryCode, string? subcategoryCode)
    {
        var category = ReportCategories.List.FirstOrDefault(category => category.Code == categoryCode);

        if (category == null)
        {
            return "";
        }

        var subcategory = category.Subcategories.FirstOrDefault(subcategory => subcategory.Code == subcategoryCode);

        return subcategory == null ? category.Name : $"{category.Name} · {subcategory.Name}";
    }

    // Her cevap seçilen kategorinin bir sorusuna ve o sorunun bir seçeneğine ait olmalı
    private static Dictionary<string, string>? ValidateAnswers(string? answersJson, string? categoryCode)
    {
        if (string.IsNullOrWhiteSpace(answersJson))
        {
            return null;
        }

        Dictionary<string, string>? answers;

        try
        {
            answers = JsonSerializer.Deserialize<Dictionary<string, string>>(answersJson);
        }
        catch (JsonException)
        {
            throw new ArgumentException("Cevaplar, değerleri metin olan bir JSON nesnesi olmalıdır.");
        }

        if (answers == null || answers.Count == 0)
        {
            return null;
        }

        if (categoryCode == null)
        {
            throw new ArgumentException("Soruları cevaplamak için önce kategori seçilmelidir.");
        }

        var questions = ReportQuestions.For(categoryCode);

        foreach (var (questionCode, optionCode) in answers)
        {
            var question = questions.FirstOrDefault(question => question.Code == questionCode);

            if (question == null)
            {
                throw new ArgumentException($"{questionCode} sorusu seçilen kategoriye ait değil.");
            }

            if (!question.Options.Any(option => option.Code == optionCode))
            {
                throw new ArgumentException($"{questionCode} sorusu için geçersiz cevap.");
            }
        }

        return answers;
    }


    public async Task<List<ReportResponseDto>> GetMineAsync (string citizenId)
    {
        var results = await _reportRepository.GetByCitizenIdAsync(citizenId);

        return await MapWithGroupAsync(results);
    }

    public async Task<ReportResponseDto?> GetMineByIdAsync(Guid reportId, string citizenId)
    {
        var report = await _reportRepository.GetCitizenReportAsync(reportId, citizenId);

        if (report == null)
        {
            return null;
        }

        return (await MapWithGroupAsync(new List<Report> { report })).Single();
    }

    // Benzer ihbar grubu: kaç kişinin bildirdiği, bağlı ihbarda ana ihbarın durumu ve önceliği.
    // Ana ihbar başka bir vatandaşın olabilir; ondan yalnızca durum ve hesaplanan öncelik döner, içeriği dönmez
    private async Task<List<ReportResponseDto>> MapWithGroupAsync(List<Report> reports)
    {
        var rootIds = reports
            .Select(report => report.DuplicateOfReportId ?? report.Id)
            .Distinct()
            .ToList();
        var reporterCounts = await _reportRepository.CountReportersAsync(rootIds);
        var roots = await _reportRepository.GetByIdsAsync(reports
            .Where(report => report.DuplicateOfReportId != null)
            .Select(report => report.DuplicateOfReportId!.Value)
            .Distinct()
            .ToList());
        var routings = await GetRoutingsAsync(rootIds);
        var infoRequests = (await _reportRepository.GetInfoRequestsAsync(reports.Select(report => report.Id).ToList()))
            .ToLookup(infoRequest => infoRequest.ReportId);

        return reports
            .Select(report =>
            {
                var response = MapToResponse(report);
                var rootId = report.DuplicateOfReportId ?? report.Id;

                response.ReportCount = reporterCounts.GetValueOrDefault(rootId, 1);

                if (report.DuplicateOfReportId != null && roots.TryGetValue(rootId, out var root))
                {
                    response.Status = DisplayedStatus(report.Status, root.Status).ToString();
                }

                response.Routing = routings.GetValueOrDefault(rootId);
                response.InfoRequests = infoRequests[report.Id]
                    .Select(infoRequest => InfoRequestUrls.ToDto(infoRequest, report.Images, InfoRequestUrls.Citizen))
                    .ToList();
                response.AwaitingInfo = response.InfoRequests.Any(infoRequest => infoRequest.AnsweredAt == null);

                return response;
            })
            .ToList();
    }

    internal static PriorityDto ToPriorityDto(PriorityResult priority)
    {
        return new PriorityDto
        {
            Score = priority.Score,
            Level = priority.Level.ToString(),
            Label = priority.Label,
            Reasons = priority.Reasons.ToList()
        };
    }

    // Bağlı ihbar ana ihbarın durumunu gösterir; "Çözüldü" hariç: o, kurum bağlı ihbarı da onaylayınca kendi durumuna yazılır
    internal static ReportStatus DisplayedStatus(ReportStatus own, ReportStatus root)
    {
        return root == ReportStatus.Resolved ? own : root;
    }

    // Kurum havuzu: kurumun ilindeki ana ihbarlar, öncelik puanına göre (eşitse eski ihbar önce).
    // Puan okurken hesaplandığı için sıralama bellekte yapılır
    // Birim hesabı yalnızca kendisine yönlendirilen (geri çekilmemiş) ihbarları görür; kurum hesabı ildeki hepsini
    private async Task<List<Report>> OnlyDepartmentsAsync(List<Report> roots, DepartmentScope? department)
    {
        if (department == null || roots.Count == 0)
        {
            return roots;
        }

        var candidates = await _routingClient.GetCandidatesAsync(roots.Select(report => report.Id).ToList());

        return roots
            .Where(report => candidates.GetValueOrDefault(report.Id, RouteCandidates.None)
                .IsVisibleFor(department.OrganizationId, department.DepartmentId))
            .ToList();
    }

    public async Task<List<PoolReportDto>> GetPoolAsync(string organizationCity, DepartmentScope? department = null)
    {
        var city = PlaceName.Normalize(organizationCity);
        var roots = await OnlyDepartmentsAsync((await _reportRepository.GetRootsWithCityAsync())
            .Where(report => PlaceName.Normalize(report.City) == city)
            .ToList(), department);

        return (await ToPoolItemsAsync(roots))
            .OrderByDescending(report => report.Priority.Score)
            .ThenBy(report => report.CreatedAt)
            .ToList();
    }

    public async Task<PoolReportDto?> GetPoolItemAsync(Guid reportId, string organizationCity, DepartmentScope? department = null)
    {
        var report = await _reportRepository.GetWithImagesAsync(reportId);

        if (report == null || report.DuplicateOfReportId != null
            || PlaceName.Normalize(report.City) != PlaceName.Normalize(organizationCity))
        {
            return null;
        }

        var roots = await OnlyDepartmentsAsync(new List<Report> { report }, department);

        return roots.Count == 0 ? null : (await ToPoolItemsAsync(roots)).Single();
    }

    // Havuz kartı: bağlı ihbar ve farklı bildiren sayısı, ek bilgi bekleniyor mu, öncelik, benzer ihbarlar
    private async Task<List<PoolReportDto>> ToPoolItemsAsync(List<Report> roots)
    {
        var rootIds = roots.Select(report => report.Id).ToList();
        var linkedCounts = await _reportRepository.CountLinkedAsync(rootIds);
        var reporterCounts = await _reportRepository.CountReportersAsync(rootIds);
        var linked = (await _reportRepository.GetLinkedWithImagesAsync(rootIds))
            .ToLookup(report => report.DuplicateOfReportId!.Value);
        var awaitingInfo = (await _reportRepository.GetInfoRequestsAsync(rootIds))
            .Where(infoRequest => infoRequest.AnsweredAt == null)
            .Select(infoRequest => infoRequest.ReportId)
            .ToHashSet();
        var now = DateTime.UtcNow;

        return roots
            .Select(report =>
            {
                var item = PoolItems.ToDto(report, linkedCounts.GetValueOrDefault(report.Id), reporterCounts.GetValueOrDefault(report.Id, 1),
                    awaitingInfo.Contains(report.Id), now);
                item.SimilarReports = PoolItems.SimilarReports(report, linked[report.Id]);
                return item;
            })
            .ToList();
    }

    public async Task<bool> MarkAcceptedAsync(Guid reportId)
    {
        return await _reportRepository.MarkInProgressAsync(reportId);
    }

    public async Task<ReportImageFile?> GetImageAsync(Guid reportId, Guid imageId, string citizenId)
    {
        var image = await _reportRepository.GetCitizenImageAsync(reportId, imageId, citizenId);

        if (image == null)
        {
            return null;
        }

        var stream = await _fileStorage.OpenReadAsync(image.StorageKey);

        if (stream == null)
        {
            return null;
        }

        return new ReportImageFile(stream, image.ContentType);
    }

    // Kurumun ilinde bir insanın bakması gereken ihbarlar: yönlendirilemeyen, herkesin reddettiği, ek bilgi bekleyen ya da
    // yanıtı gelen, uzun süredir üstlenilmeyen, yakınında benzeri olan. Yönlendirme durumu bilinmeden kuyruk kurulamaz;
    // RoutingService kapalıysa HttpRequestException yukarı çıkar (503)
    public async Task<List<ReviewQueueItemDto>> GetReviewQueueAsync(string organizationCity, DepartmentScope? department = null)
    {
        var city = PlaceName.Normalize(organizationCity);
        var roots = await OnlyDepartmentsAsync((await _reportRepository.GetRootsWithCityAsync())
            .Where(report => report.Status != ReportStatus.Resolved && PlaceName.Normalize(report.City) == city)
            .ToList(), department);
        var rootIds = roots.Select(report => report.Id).ToList();
        var routings = await _routingClient.GetSummariesAsync(rootIds);
        var linkedCounts = await _reportRepository.CountLinkedAsync(rootIds);
        var reporterCounts = await _reportRepository.CountReportersAsync(rootIds);
        var infoRequests = await _reportRepository.GetInfoRequestsAsync(rootIds);
        var latestInfo = infoRequests
            .GroupBy(infoRequest => infoRequest.ReportId)
            .ToDictionary(group => group.Key, group => group.OrderBy(item => item.CreatedAt).Last());
        var infoImages = await _reportRepository.GetInfoRequestImagesAsync(latestInfo.Values.Select(item => item.Id).ToList());
        var now = DateTime.UtcNow;
        var queue = new List<ReviewQueueItemDto>();

        foreach (var report in roots)
        {
            var routing = routings.GetValueOrDefault(report.Id) ?? new RoutingDto { State = "Unrouted" };
            var latest = latestInfo.GetValueOrDefault(report.Id);
            var duplicates = report.Status == ReportStatus.Pending
                ? await FindPossibleDuplicatesAsync(report)
                : new List<PossibleDuplicateDto>();
            var reasons = ReviewQueue.Reasons(report, routing, latest, duplicates.Count > 0, now);

            if (reasons.Count == 0)
            {
                continue;
            }

            var item = PoolItems.ToDto<ReviewQueueItemDto>(
                report, linkedCounts.GetValueOrDefault(report.Id), reporterCounts.GetValueOrDefault(report.Id, 1),
                latest is { AnsweredAt: null }, now);
            item.Reasons = reasons;
            item.Routing = routing;
            item.LatestInfoRequest = latest == null
                ? null
                : InfoRequestUrls.ToDto(latest, infoImages, InfoRequestUrls.Organization);
            item.PossibleDuplicates = duplicates;
            queue.Add(item);
        }

        return queue
            .OrderByDescending(item => item.Priority.Score)
            .ThenBy(item => item.CreatedAt)
            .ToList();
    }

    // Otomatik bağlama 30 m'de karar verir; kuyruk biraz daha geniş bakar, kararı insan verir
    private async Task<List<PossibleDuplicateDto>> FindPossibleDuplicatesAsync(Report report)
    {
        if (report.CategoryCode == null)
        {
            return new List<PossibleDuplicateDto>();
        }

        var nearby = await _reportRepository.GetNearbyOpenAsync(
            report.Location, ReviewQueue.PossibleDuplicateMeters, report.CategoryCode, 6);

        return nearby
            .Where(item => item.Report.Id != report.Id && item.Report.DuplicateOfReportId == null)
            .Take(3)
            .Select(item => new PossibleDuplicateDto
            {
                Id = item.Report.Id,
                DistanceMeters = (int)Math.Round(item.DistanceMeters),
                CreatedAt = item.Report.CreatedAt
            })
            .ToList();
    }

    // Kurum yalnızca kendi ilindeki ihbarın fotoğrafını görür; başka ildeki de 404
    public async Task<ReportImageFile?> GetPoolImageAsync(Guid reportId, Guid imageId, string organizationCity)
    {
        var report = await _reportRepository.GetByIdAsync(reportId);

        if (report == null || PlaceName.Normalize(report.City) != PlaceName.Normalize(organizationCity))
        {
            return null;
        }

        var image = await _reportRepository.GetImageAsync(reportId, imageId);

        if (image == null)
        {
            return null;
        }

        var stream = await _fileStorage.OpenReadAsync(image.StorageKey);

        return stream == null ? null : new ReportImageFile(stream, image.ContentType);
    }

    // NetTopologySuite'te X boylam, Y enlem; SRID 4326 = GPS koordinatları (WGS 84)
    private static Point ToPoint(double latitude, double longitude)
    {
        return new Point(longitude, latitude) { SRID = 4326 };
    }

    public List<CategoryDto> GetCategories()
    {
        return ReportCategories.List
            .Select(category => new CategoryDto
            {
                Code = category.Code,
                Name = category.Name,
                Subcategories = category.Subcategories
                    .Select(subcategory => new SubcategoryDto
                    {
                        Code = subcategory.Code,
                        Name = subcategory.Name
                    })
                    .ToList(),
                Questions = ReportQuestions.For(category.Code)
                    .Select(question => new QuestionDto
                    {
                        Code = question.Code,
                        Text = question.Text,
                        Type = question.Type.ToString(),
                        Options = question.Options
                            .Select(option => new QuestionOptionDto
                            {
                                Code = option.Code,
                                Text = option.Text
                            })
                            .ToList()
                    })
                    .ToList()
            })
            .ToList();
    }

    internal static Dictionary<string, string> ParseAnswers(string? answers)
    {
        return answers == null
            ? new Dictionary<string, string>()
            : JsonSerializer.Deserialize<Dictionary<string, string>>(answers) ?? new Dictionary<string, string>();
    }

    private static ReportResponseDto MapToResponse(Report report)
    {
        return new ReportResponseDto
        {
            Id = report.Id,
            Title = report.Title,
            Description = report.Description,
            CategoryCode = report.CategoryCode,
            SubcategoryCode = report.SubcategoryCode,
            Latitude = report.Latitude,
            Longitude = report.Longitude,
            LocationDescription = report.LocationDescription,
            City = report.City,
            District = report.District,
            DuplicateOfReportId = report.DuplicateOfReportId,
            Answers = ParseAnswers(report.Answers),
            Status = report.Status.ToString(),
            CreatedAt = report.CreatedAt,
            ImageUrls = report.Images
                .OrderBy(image => image.CreatedAt)
                .Select(image => InfoRequestUrls.Citizen(report.Id, image.Id))
                .ToList()
        };
    }


}