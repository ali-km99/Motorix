using Microsoft.EntityFrameworkCore;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Catalog;
using Motorix.BuildingBlocks.Text;
using Motorix.Modules.Identity.Entities;

namespace Motorix.Modules.Identity.Services;

/// <summary>
/// قراءة المعارض للسوق العام: نشط فقط (IsActive + Status=Active) + متجاوزةً فلاتر المستأجر.
/// التعقيم بالبناء: لا بيانات اشتراك أو مالية — المعرّف العام والمدينة والتواصل العام فقط.
/// </summary>
public sealed class PublicShowroomDirectory(IAppDbContext db) : IShowroomReadModel
{
    public async Task<IReadOnlyList<PublicShowroomItem>> ListActiveAsync(ShowroomFilterSpec filter, CancellationToken ct)
    {
        var rows = await ActiveQuery().ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(filter.City))
        {
            var city = ArabicTextNormalizer.Normalize(filter.City);
            rows = rows.Where(t => ArabicTextNormalizer.Normalize(t.City).Contains(city)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var q = ArabicTextNormalizer.Normalize(filter.Q);
            rows = rows.Where(t => ArabicTextNormalizer.Normalize(t.Name).Contains(q)).ToList();
        }

        if (filter.Verified == true)
        {
            rows = rows.Where(t => t.VerificationStatus == 2).ToList();
        }
        else if (filter.Verified == false)
        {
            rows = rows.Where(t => t.VerificationStatus != 2).ToList();
        }

        return rows.Select(MapItem).ToList();
    }

    public async Task<IReadOnlyList<PublicShowroomItem>> GetByIdsAsync(IReadOnlyCollection<long> tenantIds, CancellationToken ct)
    {
        if (tenantIds.Count == 0)
        {
            return [];
        }

        var ids = tenantIds.ToList();
        var rows = await ActiveQuery().Where(t => ids.Contains(t.Id)).ToListAsync(ct);
        return rows.Select(MapItem).ToList();
    }

    public async Task<PublicShowroomDetails?> GetActiveBySlugAsync(string slug, CancellationToken ct)
    {
        var key = slug.Trim().ToLowerInvariant();
        var tenant = await ActiveQuery().FirstOrDefaultAsync(t => t.Slug == key, ct);
        return tenant is null ? null : MapDetails(tenant);
    }

    public async Task<PublicShowroomDetails?> GetActiveByIdAsync(long tenantId, CancellationToken ct)
    {
        var tenant = await ActiveQuery().FirstOrDefaultAsync(t => t.Id == tenantId, ct);
        return tenant is null ? null : MapDetails(tenant);
    }

    private IQueryable<Tenants> ActiveQuery() => db.Set<Tenants>()
        .AsNoTracking()
        .IgnoreQueryFilters()
        .Where(t => t.IsActive && t.Status == 1);

    private static PublicShowroomItem MapItem(Tenants tenant) => new()
    {
        TenantId = tenant.Id,
        Slug = tenant.Slug,
        Name = tenant.Name,
        City = tenant.City,
        LogoUrl = tenant.LogoUrl,
        AverageRating = tenant.AverageRating,
        ReviewCount = tenant.ReviewCount,
        Verified = tenant.VerificationStatus == 2,
    };

    private static PublicShowroomDetails MapDetails(Tenants tenant) => new()
    {
        Showroom = MapItem(tenant),
        CoverUrl = tenant.CoverUrl,
        Description = tenant.Description,
        Phone = tenant.Phone,
        Email = tenant.Email,
        Address = tenant.Address,
        WorkingHours = tenant.WorkingHours,
        SocialLinksJson = tenant.SocialLinksJson,
        Latitude = tenant.Latitude,
        Longitude = tenant.Longitude,
    };
}
