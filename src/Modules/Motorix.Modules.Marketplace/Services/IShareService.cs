using Motorix.Modules.Marketplace.Dtos;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>مشاركات السيارات (روابط برمز + إحصاءات مشاهدات + نماذج تواصل) — صلاحية SharingManage.</summary>
public interface IShareService
{
    Task<ShareDto> CreateAsync(long carId, string? contactAddress, DateTime? expiresAt, CancellationToken ct);

    Task<IReadOnlyList<ShareDto>> ListByCarAsync(long carId, CancellationToken ct);

    Task<bool> DeactivateAsync(long shareId, CancellationToken ct);

    Task<IReadOnlyList<ContactSubmission>> GetContactsAsync(long shareId, CancellationToken ct);

    /// <summary>صفحة المشاركة العامة للزائر — تسجّل مشاهدة وترجع بيانات السيارة المعقَّمة.</summary>
    Task<SharePageDto> GetPageAsync(string token, string? ipAddress, string? userAgent, CancellationToken ct);

    Task SubmitContactAsync(string token, ContactSubmissionRequest request, CancellationToken ct);
}
