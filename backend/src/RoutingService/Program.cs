using System.Text;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

using RoutingService.Clients;
using RoutingService.Constants;
using RoutingService.Data;
using RoutingService.Repositories;
using RoutingService.Services;

var builder = WebApplication.CreateBuilder(args);

// Controller servisleri
builder.Services.AddControllers();

// OpenAPI
builder.Services.AddOpenApi();

// PostgreSQL ve Entity Framework Core (RoutingDB)
builder.Services.AddDbContext<RoutingDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("RoutingDb")
    )
);

builder.Services.AddScoped<ICandidateRepository, CandidateRepository>();
builder.Services.AddScoped<IRouteService, RouteService>();
builder.Services.AddScoped<ICandidateService, CandidateService>();

// Servisler arası istemciler; her istek X-Service-Key ile gider
var institutionServiceUrl = builder.Configuration["ServiceUrls:InstitutionService"]
    ?? throw new InvalidOperationException("InstitutionService adresi bulunamadı.");

var reportServiceUrl = builder.Configuration["ServiceUrls:ReportService"]
    ?? throw new InvalidOperationException("ReportService adresi bulunamadı.");

builder.Services.AddTransient<ServiceKeyHandler>();

builder.Services.AddHttpClient<IInstitutionClient, InstitutionClient>(client =>
{
    client.BaseAddress = new Uri(institutionServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(5);
}).AddHttpMessageHandler<ServiceKeyHandler>();

builder.Services.AddHttpClient<IReportClient, ReportClient>(client =>
{
    client.BaseAddress = new Uri(reportServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(5);
}).AddHttpMessageHandler<ServiceKeyHandler>();

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("JWT anahtarı bulunamadı.");

var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException("JWT Issuer bulunamadı.");

var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException("JWT Audience bulunamadı.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey)
            ),
            RequireSignedTokens = true,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero,
            RoleClaimType = System.Security.Claims.ClaimTypes.Role,
            NameClaimType = System.Security.Claims.ClaimTypes.NameIdentifier
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(
        AuthorizationPolicyNames.OrganizationMemberOnly,
        policy =>
        {
            policy.RequireRole(RoleNames.OrgManager, RoleNames.DepartmentManager, RoleNames.FieldStaff);
            policy.RequireClaim("institutionId");
        }
    );

    options.AddPolicy(
        AuthorizationPolicyNames.DepartmentManagerOnly,
        policy =>
        {
            policy.RequireRole(RoleNames.DepartmentManager);
            policy.RequireClaim("institutionId");
            policy.RequireClaim("departmentId");
        }
    );

    options.AddPolicy(
        AuthorizationPolicyNames.OrganizationManagerOnly,
        policy =>
        {
            policy.RequireRole(RoleNames.OrgManager);
            policy.RequireClaim("institutionId");
        }
    );
});

var app = builder.Build();

// Development ortamında OpenAPI
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();

// Entegrasyon testleri (WebApplicationFactory) için
public partial class Program;
