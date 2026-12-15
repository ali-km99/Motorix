namespace Motorix.BuildingBlocks.Catalog;

/// <summary>صف معرض لإدارة المنصة — بيانات إشرافية (حالة/توثيق/تواصل) بلا بيانات مالية.</summary>
public sealed record ShowroomAdminItem(
    long TenantId,
    string Name,
    string Slug,
    string? City,
    int Status,
    bool IsActive,
    int VerificationStatus,
    string? Phone,
    string? Email,
    decimal AverageRating,
    int ReviewCount,
    DateTime CreatedAt);
