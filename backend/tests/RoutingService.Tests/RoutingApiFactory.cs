using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using RoutingService.Clients;
using RoutingService.Data;

namespace RoutingService.Tests;

// Gerçek API hattı (yetki, filtre, controller, servis) çalışır; veritabanı bellekte, diğer servisler sahte
public class RoutingApiFactory : WebApplicationFactory<Program>
{
    public const string ServiceKey = "test-service-key";
    private const string JwtKey = "test-jwt-key-0123456789abcdef0123456789abcdef";
    private const string Issuer = "AKOP.IdentityService";
    private const string Audience = "AKOP";

    private readonly string _databaseName = Guid.NewGuid().ToString();

    public FakeInstitutionClient Institution { get; } = new();
    public FakeReportClient Reports { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // UseSetting: Program.cs ayarları Build'den önce okuduğu için ConfigureAppConfiguration'a göre erken uygulanır
        builder.UseSetting("Jwt:Key", JwtKey);
        builder.UseSetting("Jwt:Issuer", Issuer);
        builder.UseSetting("Jwt:Audience", Audience);
        builder.UseSetting("ServiceAuth:Key", ServiceKey);
        builder.UseSetting("ConnectionStrings:RoutingDb", "Host=unused");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<RoutingDbContext>>();
            services.RemoveAll(typeof(IDbContextOptionsConfiguration<RoutingDbContext>));
            services.AddDbContext<RoutingDbContext>(options => options.UseInMemoryDatabase(_databaseName));

            services.AddSingleton<IInstitutionClient>(Institution);
            services.AddSingleton<IReportClient>(Reports);
        });
    }

    public HttpClient ServiceClient(string? key = ServiceKey)
    {
        var client = CreateClient();

        if (key != null)
        {
            client.DefaultRequestHeaders.Add("X-Service-Key", key);
        }

        return client;
    }

    public HttpClient UserClient(string role, Guid? institutionId, Guid? departmentId = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new(ClaimTypes.Role, role)
        };

        if (institutionId != null)
        {
            claims.Add(new Claim("institutionId", institutionId.Value.ToString()));
        }

        if (departmentId != null)
        {
            claims.Add(new Claim("departmentId", departmentId.Value.ToString()));
        }

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = Issuer,
            Audience = Audience,
            Expires = DateTime.UtcNow.AddHours(1),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtKey)),
                SecurityAlgorithms.HmacSha256)
        });

        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return client;
    }
}

public class FakeInstitutionClient : IInstitutionClient
{
    public List<ResponsibleOrganization> Responsible { get; set; } = new();
    public List<DepartmentInfo> Departments { get; set; } = new();

    public Task<List<DepartmentInfo>> GetOwnDepartmentsAsync(string authorizationHeader, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Departments.ToList());
    }
    public int Calls { get; private set; }
    public bool Fail { get; set; }

    public Task<List<ResponsibleOrganization>> GetResponsibleAsync(
        string categoryCode, string city, string? district, CancellationToken cancellationToken = default)
    {
        Calls++;

        if (Fail)
        {
            throw new HttpRequestException("InstitutionService kapalı");
        }

        return Task.FromResult(Responsible.ToList());
    }
}

public class FakeReportClient : IReportClient
{
    public List<Guid> Accepted { get; } = new();
    public bool Fail { get; set; }

    public Task NotifyAcceptedAsync(Guid reportId, CancellationToken cancellationToken = default)
    {
        if (Fail)
        {
            throw new HttpRequestException("ReportService kapalı");
        }

        Accepted.Add(reportId);
        return Task.CompletedTask;
    }
}
