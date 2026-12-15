using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Catalog;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>واجهة السوق العام (المرحلة 10): بحث متقدم، صفحات عامة عبر slug، دليل معارض، سيارات مميزة.</summary>
public interface IPublicMarketplaceService
{
    /// <summary>بحث متقدم — تطبيع عربي + فرز متعدد + ترقيم PageSize 1–50.</summary>
    Task<PagedResult<PublicCarItem>> SearchAsync(CarFilterSpec filter, string? sort, int page, int pageSize, CancellationToken ct);

    /// <summary>صفحة سيارة عامة عبر slug — تزيد عدّاد المشاهدات؛ تُرجع null إذا كانت خفية (غير منشورة/معرض غير نشط).</summary>
    Task<PublicCarDetails?> GetCarAsync(string slug, CancellationToken ct);

    /// <summary>سيارات مميزة — المعرض الموثّق أولاً (docs/01 §3.4).</summary>
    Task<IReadOnlyList<PublicCarItem>> FeaturedAsync(int count, CancellationToken ct);

    /// <summary>دليل المعارض مع فلترة مدينة/توثيق.</summary>
    Task<PagedResult<PublicShowroomItem>> ListShowroomsAsync(ShowroomFilterSpec filter, int page, int pageSize, CancellationToken ct);

    /// <summary>صفحة معرض عامة عبر slug.</summary>
    Task<PublicShowroomDetails?> GetShowroomAsync(string slug, CancellationToken ct);
}
