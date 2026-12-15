using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Catalog;
using Motorix.BuildingBlocks.Text;

namespace Motorix.Modules.Identity.Services;

/// <summary>
/// قراءة المعارض للسوق العام: نشط فقط (IsActive + Status=Active) + متجاوزةً فلاتر المستأجر.
/// التعقيم بالبناء: لا بيانات اشتراك أو مالية — المعرّف العام والمدينة والتواصل العام فقط.
/// </summary>
public sealed class PublicShowroomDirectory(IAppDbContext db) : IShowroomReadModel
{
    public Task<IReadOnlyList<PublicShowroomItem>> ListActiveAsync(ShowroomFilterSpec filter, CancellationToken ct)
    {
        var rows = ActiveQuery().ToList();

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

        return Task.FromResult<IReadOnlyList<PublicShowroomItem>>(rows.Select(MapItem).ToList());
    }

    public Task<IReadOnlyList<PublicShowroomItem>> GetByIdsAsync(IReadOnlyCollection<long> tenantIds, CancellationToken ct)
    {
        if (tenantIds.Count == 0)
        {
            return Task.FromResult<IReadOnlyList<PublicShowroomItem>>([]);
        }

        var ids = tenantIds.ToList();
        var rows = ActiveQuery().Where(t => ids.Contains(t.Id)).ToList();
        return Task.FromResult<IReadOnlyList<PublicShowroomItem>>(rows.Select(MapItem).ToList());
    }

    public Task<PublicShowroomDetails?> GetActiveBySlugAsync(string slug, CancellationToken ct)
    {
        var key = slug.Trim().ToLowerInvariant();
        var tenant = ActiveQuery().FirstOrDefault(t => t.Slug == key);
        return Task.FromResult<PublicShowroomDetails?>(tenant is null ? null : MapDetails(tenant));
    }

    public Task<PublicShowroomDetails?> GetActiveByIdAsync(long tenantId, CancellationToken ct)
    {
        var tenant = ActiveQuery().FirstOrDefault(t => t.Id == tenantId);
        return Task.FromResult<PublicShowroomDetails?>(tenant is null ? null : MapDetails(tenant));
    }

    private IQueryable<Entities.Tenants> ActiveQuery() => db.SetUnfiltered<Entities.Tenants>()
        .Where(t => t.IsActive && t.Status == 1);

    private static PublicShowroomItem MapItem(Entities.Tenants tenant) => new()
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

    private static PublicShowroomDetails MapDetails(Entities.Tenants tenant) => new()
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
