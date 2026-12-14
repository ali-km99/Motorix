namespace Motorix.BuildingBlocks.Api;

/// <summary>نتيجة مُرقَّمة (B13: PageSize 1–50 + ترقيم لكل القوائم).</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}
