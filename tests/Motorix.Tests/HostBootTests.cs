using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Motorix.Tests;

/// <summary>
/// اختبار إقلاع الـHost الحقيقي (المرحلة 17 — التصليب): يبني مزود الخدمات تماماً كما في Program.cs
/// (بيئة التطوير = تحقق كامل عند البناء) ويعالج كل خدمات Motorix.* من الحاوية —
/// يمنع تكرار فجوات DI مثل IMemoryCache غير المسجَّل (خطأ ShareService الذي ظهر عند التشغيل المحلي).
/// </summary>
public class HostBootTests
{
    /// <summary>الإقلاع ينجح وكل خدمة Motorix قابلة للإنشاء — كل مُعاملات المنشئات مُركَّبة في الحاوية.</summary>
    [Fact]
    public void Host_boots_and_every_motorix_service_resolves()
    {
        using var factory = new MotorixWebFactory();
        using var client = factory.CreateClient();
        Assert.NotNull(client);
        Assert.True(factory.ServiceDescriptors.Count > 20, "مجموعة التسجيلات الملتقطة يجب أن تحوي خدمات Program.cs");

        var failures = new List<string>();
        using var scope = factory.Services.CreateScope();
        foreach (var descriptor in factory.ServiceDescriptors)
        {
            var type = descriptor.ServiceType;
            if (type.IsGenericTypeDefinition || type.Namespace is null)
            {
                continue;
            }

            if (!type.Namespace.StartsWith("Motorix.", StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                _ = scope.ServiceProvider.GetService(type);
            }
            catch (Exception ex)
            {
                failures.Add($"{type.FullName}: {ex.Message}");
            }
        }

        Assert.Empty(failures);
    }

    /// <summary>مسار الصحة يستجيب 200 حتى دون قاعدة بيانات (Degraded) — خط الأنابيب سليم.</summary>
    [Fact]
    public async Task Health_returns_200_without_database()
    {
        using var factory = new MotorixWebFactory();
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>جسم JSON تالف يرجع 400 VALIDATION_ERROR بالغلاف الموحد — وليس 500.</summary>
    [Fact]
    public async Task Malformed_json_body_returns_400_envelope()
    {
        using var factory = new MotorixWebFactory();
        using var client = factory.CreateClient();
        using var content = new StringContent("{ not json", Encoding.UTF8, "application/json");
        var response = await client.PostAsync("/api/v1/auth/register", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("VALIDATION_ERROR", body, StringComparison.Ordinal);
    }

    private sealed class MotorixWebFactory : WebApplicationFactory<Program>
    {
        /// <summary>مجموعة تسجيلات الخدمات كما بناها Program.cs — لتفتيشها في الاختبار.</summary>
        public IServiceCollection ServiceDescriptors { get; private set; } = new ServiceCollection();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development"); // مطابق لبيئة dotnet run — ValidateOnBuild يكشف الفجوات
            builder.UseSetting("Database:AutoMigrate", "false"); // لا اتصال بقاعدة بيانات في اختبار الإقلاع
            builder.ConfigureServices(services => ServiceDescriptors = services);
        }
    }
}
