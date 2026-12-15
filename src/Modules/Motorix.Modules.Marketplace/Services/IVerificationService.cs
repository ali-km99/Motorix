using Motorix.Modules.Marketplace.Dtos;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>توثيق المعارض بالمستندات → شارة «معرض موثوق» (docs/01 §3.5).</summary>
public interface IVerificationService
{
    /// <summary>تقديم طلب توثيق (مستند واحد على الأقل) — يضع Tenants.VerificationStatus=قيد الانتظار.</summary>
    Task<VerificationRequestDto> SubmitAsync(SubmitVerificationRequest request, CancellationToken ct);

    /// <summary>آخر طلب توثيق للمستأجر الحالي مع مستنداته.</summary>
    Task<VerificationRequestDto?> GetMyAsync(CancellationToken ct);

    /// <summary>الطلبات المعلقة للمراجعة (مراجع المنصة).</summary>
    Task<IReadOnlyList<VerificationRequestDto>> ListPendingAsync(CancellationToken ct);

    /// <summary>اعتماد → Tenants.VerificationStatus=موثوق (الشارة).</summary>
    Task<VerificationRequestDto> ApproveAsync(long verificationId, CancellationToken ct);

    /// <summary>رفض بسبب موثق → Tenants.VerificationStatus=مرفوض.</summary>
    Task<VerificationRequestDto> RejectAsync(long verificationId, string rejectionReason, CancellationToken ct);
}
