using System.Reflection;
using Motorix.Modules.Identity.Dtos;

namespace Motorix.Tests;

/// <summary>
/// DoD المرحلة الأولى: «لا يمكن تمرير TenantId من العميل».
/// كل DTO طلب في وحدة الهوية خالٍ تماماً من أي حقل مستأجر — الـ TenantId يُستخرج من JWT فقط.
/// </summary>
public class NoClientTenantIdTests
{
    private static IEnumerable<Type> DtoTypes() =>
        typeof(RegisterRequest).Assembly.GetTypes()
            .Where(t => t.IsClass && t.Namespace == "Motorix.Modules.Identity.Dtos");

    [Fact]
    public void RequestDtos_NeverContainTenantId()
    {
        // القاعدة (01 §3.1 + DoD): لا يمكن تمرير المعرّف (TenantId) من العميل أبداً.
        // سطر المستأجر (TenantSlug) واسمه مقبولان في payload التسجيل/الدخول — يتحقق منهما الخادم.
        var requestTypes = DtoTypes().Where(t => t.Name.EndsWith("Request", StringComparison.Ordinal));
        Assert.NotEmpty(requestTypes);

        foreach (var type in requestTypes)
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                Assert.DoesNotContain("tenantid", property.Name, StringComparison.OrdinalIgnoreCase);
            }

            foreach (var parameter in type.GetConstructors().SelectMany(c => c.GetParameters()))
            {
                Assert.DoesNotContain("tenantid", parameter.Name ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void LoginAndRegister_MayCarrySlug_ButNeverId()
    {
        // التوثيق الصريح للتمييز: TenantSlug مطلوب للدخول (UNIQUE (TenantId,Username)) — وليس TenantId
        var loginProps = typeof(LoginRequest).GetProperties().Select(p => p.Name).ToHashSet();
        Assert.Contains("TenantSlug", loginProps);
        Assert.DoesNotContain("TenantId", loginProps);
    }

    [Fact]
    public void ResponseDtos_MayExposeTenant_ReadonlyOnly()
    {
        // الاستجابات وحدها (MeResponse) يُسمح لها بعرض هوية المستأجر — كمعلومة قراءة لا كإدخال
        var responseTypes = DtoTypes().Where(t => t.Name.EndsWith("Response", StringComparison.Ordinal));
        foreach (var type in responseTypes)
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.Name.Contains("tenant", StringComparison.OrdinalIgnoreCase))
                {
                    // القراءة فقط = إما بلا setter أو setter من نوع init (records) — لا set قابل للتحرير
                    var setter = property.SetMethod;
                    var initOnly = setter is not null
                        && setter.ReturnParameter.GetRequiredCustomModifiers()
                            .Any(m => m.Name == "IsExternalInit");
                    Assert.True(setter is null || initOnly, $"{type.Name}.{property.Name} must be read-only");
                }
            }
        }
    }
}
