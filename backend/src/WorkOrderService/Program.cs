using System.Text;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

using WorkOrderService.Clients;
using WorkOrderService.Constants;
using WorkOrderService.Data;
using WorkOrderService.Repositories;
using WorkOrderService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddOpenApi();

// PostgreSQL ve Entity Framework Core (WorkOrderDb). Bağlantı dizesi User Secrets'ta: ConnectionStrings:WorkOrderDb
builder.Services.AddDbContext<WorkOrderDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("WorkOrderDb")
    )
);

builder.Services.AddScoped<IWorkOrderRepository, WorkOrderRepository>();
builder.Services.AddScoped<IWorkOrderService, WorkOrderManagementService>();
builder.Services.AddScoped<IFieldTeamRepository, FieldTeamRepository>();
builder.Services.AddScoped<IFieldTeamService, FieldTeamService>();

// Diğer servisler: ihbarı kimin üstlendiği (Routing), iş bitince ihbarı çözme (Report), kurumun saha personeli (Identity)
builder.Services.AddTransient<ServiceKeyHandler>();

builder.Services.AddHttpClient<IRoutingClient, RoutingClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:RoutingService"] ?? "http://localhost:5104/");
    client.Timeout = TimeSpan.FromSeconds(5);
}).AddHttpMessageHandler<ServiceKeyHandler>();

builder.Services.AddHttpClient<IReportClient, ReportClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:ReportService"] ?? "http://localhost:5103/");
    client.Timeout = TimeSpan.FromSeconds(5);
}).AddHttpMessageHandler<ServiceKeyHandler>();

// Kullanıcının JWT'si iletilir; servis anahtarı gönderilmez
builder.Services.AddHttpClient<IIdentityClient, IdentityClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:IdentityService"] ?? "http://localhost:5101/");
    client.Timeout = TimeSpan.FromSeconds(5);
});

// Birimin kategorileri (ekip uzmanlığı bunlardan seçilir); JWT iletilir
builder.Services.AddHttpClient<IInstitutionClient, InstitutionClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:InstitutionService"] ?? "http://localhost:5102/");
    client.Timeout = TimeSpan.FromSeconds(5);
});

// JWT: diğer servislerle aynı anahtar, yayıncı ve hedef (User Secrets: Jwt:Key, Jwt:Issuer, Jwt:Audience)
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
        AuthorizationPolicyNames.WorkOrderReader,
        policy =>
        {
            policy.RequireRole(RoleNames.OrgManager, RoleNames.DepartmentManager, RoleNames.FieldStaff);
            policy.RequireClaim("institutionId");
        }
    );

    options.AddPolicy(
        AuthorizationPolicyNames.WorkOrderWorker,
        policy =>
        {
            policy.RequireRole(RoleNames.DepartmentManager, RoleNames.FieldStaff);
            policy.RequireClaim("institutionId");
        }
    );

    options.AddPolicy(
        AuthorizationPolicyNames.FieldStaffOnly,
        policy =>
        {
            policy.RequireRole(RoleNames.FieldStaff);
            policy.RequireClaim("institutionId");
        }
    );

    options.AddPolicy(
        AuthorizationPolicyNames.TeamReader,
        policy =>
        {
            policy.RequireRole(RoleNames.OrgManager, RoleNames.DepartmentManager);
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
});

var app = builder.Build();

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
