using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.Infrastructure;
using Motorix.Infrastructure.Persistence;
using Motorix.Infrastructure.Persistence.Seed;
using Motorix.Modules.Dealer;
using Motorix.Modules.Identity;
using Motorix.Modules.Identity.Auth;
using Motorix.Modules.Identity.Endpoints;
using Motorix.Modules.Marketplace;
using Motorix.Modules.Platform;
using Motorix.Modules.Finance;
using Motorix.Web.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddJsonConsole(options =>
{
    options.JsonWriterOptions = new System.Text.Json.JsonWriterOptions { Indented = false };
    options.IncludeScopes = true;
});

var connectionString = builder.Configuration.GetConnectionString("Motorix")
    ?? "Server=localhost,1433;Database=Motorix;User Id=sa;Password=Your_strong_password123;TrustServerCertificate=True;Encrypt=False";

// JWT (01 §4): Access 60 دقيقة + Refresh 7 أيام — المفتاح من الإعدادات (بيئة التطوير فقط هنا)
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

builder.Services.AddMotorixInfrastructure(connectionString);
builder.Services.AddIdentityModule(jwtOptions);
builder.Services.AddDealerModule();
builder.Services.AddFinanceModule();
builder.Services.AddMarketplaceModule();
builder.Services.AddSingleton(
    new Motorix.Modules.Marketplace.MarketplacePublicOptions(
        builder.Configuration["Marketplace:PublicBaseUrl"] ?? "http://localhost"));
builder.Services.AddPlatformModule();

// سياقات الهوية من ادعاءات JWT فقط — لا TenantId من العميل أبداً (01 §3.1)
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext>(sp =>
    new ClaimsTenantContext(sp.GetRequiredService<IHttpContextAccessor>().HttpContext?.User));
builder.Services.AddScoped<ICurrentUser>(sp =>
    new ClaimsCurrentUser(sp.GetRequiredService<IHttpContextAccessor>().HttpContext?.User));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false; // ادعاءات خام: sub / tenantId / role / permission
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "sub",
            RoleClaimType = "role",
        };
    });
builder.Services.AddAuthorization();

// تحديد المعدل (01 §4 B7): عام 300/دقيقة لكل IP + مصادقة 10/5 دقائق — الرد 429 بغلاف ApiResponse
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
        }

        context.HttpContext.Response.ContentType = "application/json";
        var envelope = ApiResponse<object>.Fail(
            new ApiError { Code = ErrorCodes.RateLimited, Message = "rate limit exceeded" },
            context.HttpContext.TraceIdentifier);
        await context.HttpContext.Response.WriteAsJsonAsync(envelope, ct);
    };

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        if (httpContext.Request.Path.StartsWithSegments("/health"))
        {
            return RateLimitPartition.GetNoLimiter("health");
        }

        var partition = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 300,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    });

    options.AddPolicy("auth", httpContext =>
    {
        var partition = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(5),
            QueueLimit = 0,
        });
    });

    // B7: مشاركة عامة 30/دقيقة لكل IP
    options.AddPolicy("shares", httpContext =>
    {
        var partition = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 30,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    });

    // B7: بلاغات/نماذج تواصل 10/10 دقائق لكل IP
    options.AddPolicy("reports", httpContext =>
    {
        var partition = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(10),
            QueueLimit = 0,
        });
    });
});

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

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

// وحدة الهوية: /api/v1/auth/* + /api/v1/users/*
app.MapIdentityEndpoints();
app.MapFinanceEndpoints();
app.MapDealerEndpoints();
app.MapMarketplaceEndpoints();
app.MapPlatformEndpoints();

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
