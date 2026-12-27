namespace WorkOrderService.Clients;

// Servisler arası isteklere X-Service-Key başlığını ekler. Anahtar "ServiceAuth:Key" ayarında (User Secrets), diğer servislerle aynı
public class ServiceKeyHandler : DelegatingHandler
{
    public const string HeaderName = "X-Service-Key";

    private readonly IConfiguration _configuration;

    public ServiceKeyHandler(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.TryAddWithoutValidation(HeaderName, _configuration["ServiceAuth:Key"]);

        return base.SendAsync(request, cancellationToken);
    }
}
