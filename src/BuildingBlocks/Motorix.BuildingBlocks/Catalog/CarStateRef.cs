namespace Motorix.BuildingBlocks.Catalog;

/// <summary>مرجع حالة سيارة خفيف للعمليات الثانوية (أحداث/بلاغات/مشاركات) — بلا حقول خاصة.</summary>
public sealed record CarStateRef(long Id, long TenantId, int ListingStatus, bool IsDeleted, string Slug);
