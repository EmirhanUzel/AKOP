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

using WorkOrderService.Data;

namespace WorkOrderService.Tests;

// Gerçek API hattı (yetki, controller, servis) çalışır; veritabanı bellekte
public class WorkOrderApiFactory : WebApplicationFactory<Program>
{
    private const string JwtKey = "test-jwt-key-0123456789abcdef0123456789abcdef";
    private const string Issuer = "AKOP.IdentityService";
    private const string Audience = "AKOP";

    private readonly string _databaseName = Guid.NewGuid().ToString();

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
