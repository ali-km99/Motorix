using System.Diagnostics;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.Infrastructure;
using Motorix.Infrastructure.Persistence;
using Motorix.Infrastructure.Persistence.Seed;
using Motorix.Modules.Dealer;
using Motorix.Modules.Identity;
using Motorix.Modules.Marketplace;
using Motorix.Modules.Platform;
using Motorix.Modules.Treasury;
using Motorix.Web.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddJsonConsole(options =>
{
    options.JsonWriterOptions = new System.Text.Json.JsonWriterOptions { Indented = false };
    options.IncludeScopes = true;
});

var connectionString = builder.Configuration.GetConnectionString("Motorix")
    ?? "Server=localhost,1433;Database=Motorix;User Id=sa;Password=Your_strong_password123;TrustServerCertificate=True;Encrypt=False";

builder.Services.AddMotorixInfrastructure(connectionString);
builder.Services.AddIdentityModule();
builder.Services.AddDealerModule();
builder.Services.AddTreasuryModule();
builder.Services.AddMarketplaceModule();
builder.Services.AddPlatformModule();

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();

// الترقيم: /api/v1/... + غلاف ApiResponse + health (01 §4 المراقبة)
app.MapGet("/health", async (MotorixDbContext db) =>
{
    var canConnect = await db.Database.CanConnectAsync();
    return Results.Ok(new
    {
        status = canConnect ? "Healthy" : "Degraded",
        database = canConnect,
        utc = DateTime.UtcNow,
    });
});

app.MapGet("/api/v1/system/info", (MotorixDbContext db, IClock clock) =>
{
    var data = new
    {
        application = "Motorix",
        version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0",
        schemaVersion = Motorix.Infrastructure.Persistence.Migrations.MigrationIds.InitialCreate,
        utc = clock.UtcNow,
    };
    return Results.Ok(ApiResponse<object>.Ok(data, Activity.Current?.Id ?? "system"));
});

// ترحيلات EF تلقائية + التزيين عند الإقلاع (01 §4 «ترحيلات EF تلقائية»)
if (app.Configuration.GetValue("Database:AutoMigrate", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<MotorixDbContext>();
    await db.Database.MigrateAsync();
    await DatabaseSeeder.SeedGlobalAsync(db);
}

app.Run();

public partial class Program
{
}
