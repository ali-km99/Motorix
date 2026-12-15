namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>إنشاء رابط مشاركة (جهة اتصال اختيارية + انتهاء صلاحية اختياري).</summary>
public sealed record CreateShareRequest(string? ContactAddress, DateTime? ExpiresAt);
