using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using ReportService.Clients;
using ReportService.Constants;
using ReportService.Services;

namespace ReportService.Controllers;

// ReportsController vatandaşa ait; havuz kurum kullanıcılarına
[ApiController]
[Route("api/Reports/pool")]
[Authorize(Policy = AuthorizationPolicyNames.OrganizationMemberOnly)]
public class PoolController : ControllerBase
{
    private readonly IReportService _reportService;
    private readonly IOrganizationClient _organizationClient;
    private readonly IWorkOrderClient _workOrderClient;

    public PoolController(IReportService reportService, IOrganizationClient organizationClient, IWorkOrderClient workOrderClient)
    {
        _reportService = reportService;
        _organizationClient = organizationClient;
        _workOrderClient = workOrderClient;
    }

    // Kurumun ilindeki ana ihbarlar, önceliğe göre sıralı. Kurumun ili istemciden alınmaz, InstitutionService'ten okunur
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var (reviewer, error) = await CurrentOrganization.ResolveAsync(this, _organizationClient);

        if (reviewer == null)
        {
            return error!;
        }

        try
        {
            return Ok(await _reportService.GetPoolAsync(reviewer.City, Scope(reviewer)));
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Yönlendirme servisine ulaşılamadı; birimin ihbarları süzülemedi.");
        }
    }

    // İnceleme kuyruğu: havuzdaki ihbarlardan bir insanın bakması gerekenler, nedenleriyle
    [HttpGet("~/api/Reports/review-queue")]
    public async Task<IActionResult> GetReviewQueue()
    {
        var (reviewer, error) = await CurrentOrganization.ResolveAsync(this, _organizationClient);

        if (reviewer == null)
        {
            return error!;
        }

        try
        {
            return Ok(await _reportService.GetReviewQueueAsync(reviewer.City, Scope(reviewer)));
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Yönlendirme servisine ulaşılamadı; kuyruk oluşturulamadı.");
        }
    }

    private static DepartmentScope? Scope(Reviewer reviewer) =>
        reviewer.DepartmentId == null ? null : new DepartmentScope(reviewer.OrganizationId, reviewer.DepartmentId.Value);

    // Tek ihbar, havuz kartıyla aynı biçimde. Saha personeli yalnızca kendisine iş emri atanmış ihbarı görür,
    // birim hesabı yalnızca birimine yönlendirileni; görmediği ihbar 404 (varlığı sızmaz)
    [HttpGet("{reportId:guid}")]
    public async Task<IActionResult> GetOne(Guid reportId)
    {
        var (reviewer, error) = await CurrentOrganization.ResolveAsync(this, _organizationClient);

        if (reviewer == null)
        {
            return error!;
        }

        try
        {
            if (User.IsInRole(RoleNames.FieldStaff)
                && !await _workOrderClient.IsAssignedAsync(reportId, reviewer.OrganizationId, reviewer.UserId))
            {
                return NotFound();
            }

            var item = await _reportService.GetPoolItemAsync(reportId, reviewer.City, Scope(reviewer));

            return item == null ? NotFound() : Ok(item);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "İş emri ya da yönlendirme servisine ulaşılamadı.");
        }
    }

    [HttpGet("{reportId:guid}/images/{imageId:guid}")]
    public async Task<IActionResult> GetImage(Guid reportId, Guid imageId)
    {
        var (reviewer, error) = await CurrentOrganization.ResolveAsync(this, _organizationClient);

        if (reviewer == null)
        {
            return error!;
        }

        var image = await _reportService.GetPoolImageAsync(reportId, imageId, reviewer.City);

        if (image == null)
        {
            return NotFound();
        }

        return File(image.Content, image.ContentType);
    }
}
