using Microsoft.EntityFrameworkCore;

using WorkOrderService.Data;

var builder = WebApplication.CreateBuilder(args);

// PostgreSQL ve Entity Framework Core (WorkOrderDb). Bağlantı dizesi User Secrets'ta: ConnectionStrings:WorkOrderDb
builder.Services.AddDbContext<WorkOrderDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("WorkOrderDb")
    )
);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
