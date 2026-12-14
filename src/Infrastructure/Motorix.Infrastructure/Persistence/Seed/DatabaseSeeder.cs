using Microsoft.EntityFrameworkCore;
using Motorix.Modules.Dealer.Entities;
using Motorix.Modules.Identity;
using Motorix.Modules.Identity.Entities;
using Motorix.Modules.Platform.Entities;
using Motorix.Modules.Finance.Entities;
using Motorix.BuildingBlocks.Auth;

namespace Motorix.Infrastructure.Persistence.Seed;

/// <summary>التزيين العالمي (idempotent) — يُستدعى عند الإقلاع على DB فارغة (02 §11).</summary>
public static class DatabaseSeeder
{
    public static async Task SeedGlobalAsync(MotorixDbContext db, CancellationToken ct = default)
    {
        if (!await db.Set<Currencies>().AnyAsync(ct))
        {
            db.Set<Currencies>().AddRange(GlobalSeedData.Currencies.Select(c => new Currencies
            {
                Code = c.Code,
                Name = c.Name,
                MinorUnits = c.MinorUnits,
                IsActive = true,
            }));
        }

        if (!await db.Set<CarStatuses>().AnyAsync(ct))
        {
            db.Set<CarStatuses>().AddRange(GlobalSeedData.CarStatuses.Select(s => new CarStatuses
            {
                Id = s.Id,
                Name = s.Name,
            }));
        }

        if (!await db.Set<Permissions>().AnyAsync(ct))
        {
            db.Set<Permissions>().AddRange(PermissionCatalog.All.Select(p => new Permissions
            {
                Code = p.Code,
                Name = p.Name,
                Category = p.Category,
            }));
        }

        await db.SaveChangesAsync(ct);

        await SeedPlansAsync(db, ct);
    }

    private static async Task SeedPlansAsync(MotorixDbContext db, CancellationToken ct)
    {
        if (await db.Set<SubscriptionPlans>().AnyAsync(ct))
        {
            return;
        }

        var plans = new Dictionary<string, SubscriptionPlans>();
        foreach (var (code, name) in GlobalSeedData.Plans)
        {
            var plan = new SubscriptionPlans { Code = code, Name = name, IsActive = true };
            plans[code] = plan;
            db.Set<SubscriptionPlans>().Add(plan);
        }

        var features = new Dictionary<string, SubscriptionFeatures>();
        foreach (var (code, name, type) in GlobalSeedData.Features)
        {
            var feature = new SubscriptionFeatures { Code = code, Name = name, Type = type };
            features[code] = feature;
            db.Set<SubscriptionFeatures>().Add(feature);
        }

        await db.SaveChangesAsync(ct); // توليد المعرفات

        foreach (var (featureCode, basic, professional, business) in GlobalSeedData.PlanGrid)
        {
            var feature = features[featureCode];
            foreach (var (planCode, value) in new[] { ("basic", basic), ("professional", professional), ("business", business) })
            {
                db.Set<PlanFeatures>().Add(new PlanFeatures
                {
                    PlanId = plans[planCode].Id,
                    FeatureId = feature.Id,
                    BooleanValue = feature.Type == 0 && value != 0,
                    NumericValue = feature.Type == 1 ? value : 0,
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
