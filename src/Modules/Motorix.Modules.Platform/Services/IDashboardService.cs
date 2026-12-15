using Motorix.BuildingBlocks.Catalog;
using Motorix.Modules.Platform.Dtos;

namespace Motorix.Modules.Platform.Services;

/// <summary>لوحة المنصة (المرحلة 13): مؤشرات + إدارة المعارض وحالاتهم + إحصاءات السوق.</summary>
public interface IDashboardService
{
    /// <summary>لوحة المؤشرات: معارض/اشتراكات/إيراد/طوابير معلقة + لقطة السوق.</summary>
    Task<PlatformDashboardDto> GetDashboardAsync(CancellationToken ct);

    /// <summary>كل المعارض للإشراف (فلترة مدينة/توثيق/نص).</summary>
    Task<IReadOnlyList<ShowroomAdminItem>> ListShowroomsAsync(ShowroomFilterSpec filter, CancellationToken ct);

    /// <summary>معرض بالمعرّف للإشراف — null إذا لم يوجد.</summary>
    Task<ShowroomAdminItem?> GetShowroomAsync(long tenantId, CancellationToken ct);

    /// <summary>تغيير حالة المعرض (نشط/موقوف/مرفوض) — false إذا لم يوجد.</summary>
    Task<ShowroomAdminItem?> SetShowroomStatusAsync(long tenantId, int status, bool isActive, CancellationToken ct);
}
