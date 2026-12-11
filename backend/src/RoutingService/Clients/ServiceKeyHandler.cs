using RoutingService.Filters;

namespace RoutingService.Clients;

// Servisler arası isteklere X-Service-Key başlığını ekler
public class ServiceKeyHandler : DelegatingHandler
{
    private readonly IConfiguration _configuration;

    public ServiceKeyHandler(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.TryAddWithoutValidation(RequireServiceKeyAttribute.HeaderName, _configuration["ServiceAuth:Key"]);

        return base.SendAsync(request, cancellationToken);
    }
}
