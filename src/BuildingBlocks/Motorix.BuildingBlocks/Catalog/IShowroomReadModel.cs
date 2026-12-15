namespace Motorix.BuildingBlocks.Catalog;

/// <summary>
/// عقد قراءة المعارض للسوق العام — تُنفَّذ في وحدة الهوية (Tenants).
/// يعيد المعارض النشطة فقط (IsActive + Status=Active) — المعرض غير النشط غير مرئي في السوق.
/// </summary>
public interface IShowroomReadModel
{
    Task<IReadOnlyList<PublicShowroomItem>> ListActiveAsync(ShowroomFilterSpec filter, CancellationToken ct);

    /// <summary>معرض نشط بالمعرّف — للدمج مع نتائج السيارات (المفقود = غير نشط = يُستبعد).</summary>
    Task<IReadOnlyList<PublicShowroomItem>> GetByIdsAsync(IReadOnlyCollection<long> tenantIds, CancellationToken ct);

    Task<PublicShowroomDetails?> GetActiveBySlugAsync(string slug, CancellationToken ct);

    Task<PublicShowroomDetails?> GetActiveByIdAsync(long tenantId, CancellationToken ct);
}
