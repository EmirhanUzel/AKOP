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

using WorkOrderService.Clients;
using WorkOrderService.Data;

namespace WorkOrderService.Tests;

// Gerçek API hattı (yetki, controller, servis) çalışır; veritabanı bellekte
public class WorkOrderApiFactory : WebApplicationFactory<Program>
{
    private const string JwtKey = "test-jwt-key-0123456789abcdef0123456789abcdef";
    private const string Issuer = "AKOP.IdentityService";
    private const string Audience = "AKOP";

    private readonly string _databaseName = Guid.NewGuid().ToString();

    // Diğer servisler sahte: testler üstleneni, çözülen ihbarları ve kurumun personelini buradan ayarlar/okur
    public FakeRoutingClient Routing { get; } = new();
    public FakeReportClient Report { get; } = new();
    public FakeIdentityClient Identity { get; } = new();
    public FakeInstitutionClient Institution { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", JwtKey);
        builder.UseSetting("Jwt:Issuer", Issuer);
        builder.UseSetting("Jwt:Audience", Audience);
        builder.UseSetting("ConnectionStrings:WorkOrderDb", "Host=unused");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<WorkOrderDbContext>>();
            services.RemoveAll(typeof(IDbContextOptionsConfiguration<WorkOrderDbContext>));
            services.AddDbContext<WorkOrderDbContext>(options => options.UseInMemoryDatabase(_databaseName));
            services.RemoveAll<IRoutingClient>();
            services.RemoveAll<IReportClient>();
            services.RemoveAll<IIdentityClient>();
            services.RemoveAll<IInstitutionClient>();
            services.AddSingleton<IInstitutionClient>(Institution);
            services.AddSingleton<IRoutingClient>(Routing);
            services.AddSingleton<IReportClient>(Report);
            services.AddSingleton<IIdentityClient>(Identity);
        });
    }

    public HttpClient UserClient(string role, Guid institutionId, Guid? departmentId = null, string? userId = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId ?? Guid.NewGuid().ToString()),
            new(ClaimTypes.Role, role),
            new("institutionId", institutionId.ToString())
        };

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

public class FakeRoutingClient : IRoutingClient
{
    public AcceptedBy Default { get; set; } = new(null, null);
    public Dictionary<Guid, AcceptedBy> ByReport { get; } = new();
    public bool Fails { get; set; }

    public Task<AcceptedBy> GetAcceptedByAsync(Guid reportId)
    {
        if (Fails)
        {
            throw new HttpRequestException("kapalı");
        }

        return Task.FromResult(ByReport.GetValueOrDefault(reportId, Default));
    }
}

public class FakeReportClient : IReportClient
{
    public List<(Guid ReportId, Guid DepartmentId)> Resolved { get; } = new();
    public string? Refusal { get; set; }
    public bool Fails { get; set; }

    public Task ResolveAsync(Guid reportId, Guid organizationId, Guid departmentId)
    {
        if (Fails)
        {
            throw new HttpRequestException("kapalı");
        }

        if (Refusal != null)
        {
            throw new InvalidOperationException($"İhbar çözülemedi: {Refusal}");
        }

        Resolved.Add((reportId, departmentId));
        return Task.CompletedTask;
    }
}

public class FakeIdentityClient : IIdentityClient
{
    public List<FieldStaff> Staff { get; } = new()
    {
        new("staff-ali", "Ali Yılmaz"),
        new("staff-veli", "Veli Demir")
    };

    public Task<List<FieldStaff>> GetFieldStaffAsync(string authorizationHeader) => Task.FromResult(Staff);
}

public class FakeInstitutionClient : IInstitutionClient
{
    public List<DepartmentInfo> Departments { get; } = new();

    public Task<List<DepartmentInfo>> GetOwnDepartmentsAsync(string authorizationHeader) => Task.FromResult(Departments);
}
