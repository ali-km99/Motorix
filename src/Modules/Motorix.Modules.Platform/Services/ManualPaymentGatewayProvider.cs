using System.Security.Cryptography;
using Motorix.BuildingBlocks.Subscriptions;

namespace Motorix.Modules.Platform.Services;

/// <summary>
/// بوابة الدفع اليدوية (الافتراضية): نقد/تحويل/سداد/تجارو — تأكيد يدوي بمولّد مرجع داخلي.
/// بوابات إلكترونية لاحقة (تجارو باي/موبي مال/إدفع لي) تُسجَّل كـ IPaymentGatewayProvider إضافية.
/// </summary>
public sealed class ManualPaymentGatewayProvider : IPaymentGatewayProvider
{
    public string Code => "manual";

    public bool Supports(int method) => true;

    public Task<GatewayChargeResult> ChargeAsync(GatewayChargeRequest request, CancellationToken ct)
    {
        var reference = string.IsNullOrWhiteSpace(request.TransactionReference)
            ? "REF-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant()
            : request.TransactionReference.Trim();
        return Task.FromResult(new GatewayChargeResult(true, reference, null));
    }
}
