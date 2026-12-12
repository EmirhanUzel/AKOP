using System.Security.Cryptography;
using System.Text;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace RoutingService.Filters;

// Servisler arası uçlar: X-Service-Key başlığı ister. Vatandaşın JWT'si iletilmez; iletilseydi vatandaş istediği ihbarı yönlendirebilirdi.
// Anahtar "ServiceAuth:Key" ayarında, user-secrets ya da gitignore'daki appsettings.Development.json'da durur, repoya girmez. InstitutionService ve ReportService'te aynı kod
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class RequireServiceKeyAttribute : Attribute, IAuthorizationFilter
{
    public const string HeaderName = "X-Service-Key";

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var expected = configuration["ServiceAuth:Key"];

        if (string.IsNullOrEmpty(expected))
        {
            var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<RequireServiceKeyAttribute>>();
            logger.LogError("ServiceAuth:Key ayarı yok; servisler arası uçlar kapalı.");
            context.Result = new StatusCodeResult(StatusCodes.Status503ServiceUnavailable);
            return;
        }

        var provided = context.HttpContext.Request.Headers[HeaderName].ToString();

        // Sabit süreli karşılaştırma: anahtar karakter karakter tahmin edilemesin
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected)))
        {
            context.Result = new UnauthorizedResult();
        }
    }
}
