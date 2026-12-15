using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Platform.Dtos;
using Motorix.Modules.Platform.Entities;

namespace Motorix.Modules.Platform.Services;

/// <summary>
/// الخطط والميزات الديناميكية: أعلام منطقية + حدود عددية (-1 غير محدود) — docs/01 §3.6.
/// الكود فريد لكل خطة/ميزة (409 عند التكرار).
/// </summary>
public sealed class PlanService(IAppDbContext db, IClock clock) : IPlanService
{
    public Task<IReadOnlyList<PlanDto>> ListPlansAsync(CancellationToken ct)
    {
        var rows = db.Set<SubscriptionPlans>().OrderBy(p => p.Id).ToList();
        return Task.FromResult<IReadOnlyList<PlanDto>>(rows.Select(MapPlan).ToList());
    }

    public async Task<PlanDto> CreatePlanAsync(CreatePlanRequest request, CancellationToken ct)
    {
        var code = (request.Code ?? string.Empty).Trim().ToLowerInvariant();
        if (code.Length == 0 || string.IsNullOrWhiteSpace(request.Name))
        {
            throw new AppValidationException("plan code and name are required");
        }

        if (db.Set<SubscriptionPlans>().Any(p => p.Code == code))
        {
            throw new ConflictException("plan code already exists");
        }

        var plan = new SubscriptionPlans
        {
            Code = code,
            Name = request.Name.Trim(),
            IsActive = true,
            CreatedAt = clock.UtcNow,
            UpdatedAt = clock.UtcNow,
        };
        db.Add(plan);
        await db.SaveChangesAsync(ct);
        return MapPlan(plan);
    }

    public Task<IReadOnlyList<FeatureDto>> ListFeaturesAsync(CancellationToken ct)
    {
        var rows = db.Set<SubscriptionFeatures>().OrderBy(f => f.Id).ToList();
        return Task.FromResult<IReadOnlyList<FeatureDto>>(rows.Select(MapFeature).ToList());
    }

    public async Task<FeatureDto> CreateFeatureAsync(CreateFeatureRequest request, CancellationToken ct)
    {
        var code = (request.Code ?? string.Empty).Trim();
        if (code.Length == 0 || string.IsNullOrWhiteSpace(request.Name))
        {
            throw new AppValidationException("feature code and name are required");
        }

        if (request.Type is not (0 or 1))
        {
            throw new AppValidationException("feature type must be 0 (boolean) or 1 (numeric)");
        }

        if (db.Set<SubscriptionFeatures>().Any(f => f.Code == code))
        {
            throw new ConflictException("feature code already exists");
        }

        var feature = new SubscriptionFeatures
        {
            Code = code,
            Name = request.Name.Trim(),
            Type = request.Type,
        };
        db.Add(feature);
        await db.SaveChangesAsync(ct);
        return MapFeature(feature);
    }

    public Task<IReadOnlyList<PlanFeatureValueDto>> GetPlanFeaturesAsync(long planId, CancellationToken ct)
    {
        _ = RequirePlan(planId);
        return Task.FromResult<IReadOnlyList<PlanFeatureValueDto>>(ReadGrid(planId));
    }

    public async Task<IReadOnlyList<PlanFeatureValueDto>> SetPlanFeaturesAsync(long planId, SetPlanFeaturesRequest request, CancellationToken ct)
    {
        _ = RequirePlan(planId);
        var features = db.Set<SubscriptionFeatures>().ToList();

        foreach (var value in request.Features)
        {
            var feature = features.FirstOrDefault(f => f.Code == value.FeatureCode)
                ?? throw new AppValidationException("unknown feature code: " + value.FeatureCode);
            if (feature.Type == 1 && value.NumericValue < -1)
            {
                throw new AppValidationException("numeric value must be >= 0 or -1 (unlimited)");
            }
        }

        var existing = db.Set<PlanFeatures>().Where(p => p.PlanId == planId).ToList();
        foreach (var row in existing)
        {
            db.Remove(row);
        }

        foreach (var value in request.Features)
        {
            var feature = features.First(f => f.Code == value.FeatureCode);
            db.Add(new PlanFeatures
            {
                PlanId = planId,
                FeatureId = feature.Id,
                BooleanValue = feature.Type == 0 && value.BooleanValue,
                NumericValue = feature.Type == 1 ? value.NumericValue : 0,
            });
        }

        await db.SaveChangesAsync(ct);
        return ReadGrid(planId);
    }

    private SubscriptionPlans RequirePlan(long planId) =>
        db.Set<SubscriptionPlans>().FirstOrDefault(p => p.Id == planId)
            ?? throw new NotFoundException("plan not found");

    private List<PlanFeatureValueDto> ReadGrid(long planId)
    {
        var features = db.Set<SubscriptionFeatures>().ToList();
        var grid = db.Set<PlanFeatures>().Where(p => p.PlanId == planId).ToList();
        return grid
            .Select(row =>
            {
                var feature = features.First(f => f.Id == row.FeatureId);
                return new PlanFeatureValueDto(feature.Code, feature.Type, row.BooleanValue, row.NumericValue);
            })
            .OrderBy(v => v.FeatureCode)
            .ToList();
    }

    private static PlanDto MapPlan(SubscriptionPlans plan) => new(plan.Id, plan.Code, plan.Name, plan.IsActive);

    private static FeatureDto MapFeature(SubscriptionFeatures feature) => new(feature.Id, feature.Code, feature.Name, feature.Type);
}
