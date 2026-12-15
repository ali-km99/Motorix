using Microsoft.EntityFrameworkCore;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Constants;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Infrastructure.Persistence.Seed;

/// <summary>
/// تجهيز بيانات المستأجر عند الإنشاء (02 §11):
/// دليل حسابات قالب + فترة جارية مفتوحة + تصنيفات مصروفات.
/// </summary>
public sealed class TenantProvisionerService : ITenantProvisioner
{
    private readonly MotorixDbContext _db;

    public TenantProvisionerService(MotorixDbContext db)
    {
        _db = db;
    }

    public Task ProvisionAsync(long tenantId, CancellationToken cancellationToken = default) =>
        ProvisionAsync(_db, tenantId, cancellationToken);

    /// <summary>قالب دليل الحسابات (02 §11): نقد، مخزون، عملاء، موردون، إيرادات، COGS، مصروفات، عمولات، فروقات عملة، حقوق ملكية.</summary>
    public static readonly (string Code, string Name, int AccountType, int NormalSide)[] ChartTemplate =
    {
        ("1000", "النقد والبنوك", 0, 0),
        ("1200", "مخزون المركبات", 0, 0),
        ("1300", "العملاء (ذمم مدينة)", 0, 0),
        ("2000", "الموردون (ذمم دائنة)", 1, 1),
        ("3000", "حقوق الملكية", 2, 1),
        ("4000", "إيرادات المبيعات", 3, 1),
        ("5000", "تكلفة المبيعات (COGS)", 4, 0),
        ("6000", "مصروفات تشغيلية", 4, 0),
        ("6100", "عمولات الصرافة", 4, 0),
        ("6200", "فروقات عملة محققة", 4, 0),
        ("6300", "فروقات عملة غير محققة", 4, 0),
    };

    /// <summary>تصنيفات مصروفات تشغيلية مبدئية قابلة للتعديل (02 §11).</summary>
    public static readonly string[] ExpenseCategoryNames =
    {
        "رواتب وأجور",
        "إيجار",
        "كهرباء وماء",
        "إنترنت واتصالات",
        "صيانة",
        "تسويق وإعلان",
        "مصاريف بنكية",
        "أخرى",
    };

    private static async Task ProvisionAsync(MotorixDbContext db, long tenantId, CancellationToken ct = default)
    {
        if (!await db.Set<ChartOfAccounts>().AnyAsync(c => c.TenantId == tenantId, ct))
        {
            db.Set<ChartOfAccounts>().AddRange(ChartTemplate.Select(a => new ChartOfAccounts
            {
                TenantId = tenantId,
                Code = a.Code,
                Name = a.Name,
                AccountType = a.AccountType,
                NormalSide = a.NormalSide,
                IsSystem = true,
                IsActive = true,
            }));
        }

        var now = DateTime.UtcNow;
        var periodKey = now.ToString("yyyy-MM");
        if (!await db.Set<AccountingPeriods>().AnyAsync(p => p.TenantId == tenantId && p.PeriodKey == periodKey, ct))
        {
            var start = new DateTime(now.Year, now.Month, 1);
            db.Set<AccountingPeriods>().Add(new AccountingPeriods
            {
                TenantId = tenantId,
                PeriodKey = periodKey,
                StartDate = start,
                EndDate = start.AddMonths(1).AddDays(-1),
                Status = (int)AccountingPeriodStatus.Open,
            });
        }

        if (!await db.Set<ExpenseCategories>().AnyAsync(e => e.TenantId == tenantId, ct))
        {
            db.Set<ExpenseCategories>().AddRange(ExpenseCategoryNames.Select(name => new ExpenseCategories
            {
                TenantId = tenantId,
                Name = name,
            }));
        }

        // اشتراك افتراضي «أساسية» عند إنشاء المستأجر (docs/01 §3.6 — حدود الخطة تُفرض فعلياً)
        if (!await db.Set<Motorix.Modules.Platform.Entities.TenantSubscriptions>().AnyAsync(s => s.TenantId == tenantId, ct))
        {
            var basic = await db.Set<Motorix.Modules.Platform.Entities.SubscriptionPlans>()
                .FirstOrDefaultAsync(p => p.Code == "basic", ct);
            if (basic is not null)
            {
                db.Set<Motorix.Modules.Platform.Entities.TenantSubscriptions>().Add(new Motorix.Modules.Platform.Entities.TenantSubscriptions
                {
                    TenantId = tenantId,
                    PlanId = basic.Id,
                    IsActive = true,
                    StartedAt = now,
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
