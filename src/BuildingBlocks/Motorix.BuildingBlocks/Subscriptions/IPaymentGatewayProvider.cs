namespace Motorix.BuildingBlocks.Subscriptions;

/// <summary>
/// بوابة دفع قابلة للتوسعة (docs/01 §3.6 — `IPaymentGatewayProvider`).
/// كل بوابة تعلن طرق الدفع التي تدعمها؛ التسجيل اليدوي هو البوابة الافتراضية.
/// </summary>
public interface IPaymentGatewayProvider
{
    /// <summary>كود البوابة (مثلًا manual / tadawulpay).</summary>
    string Code { get; }

    /// <summary>هل تدعم البوابة طريقة الدفع هذه؟</summary>
    bool Supports(int method);

    /// <summary>تنفيذ/تأكيد عملية الدفع — تُرجع المرجع والحالة.</summary>
    Task<GatewayChargeResult> ChargeAsync(GatewayChargeRequest request, CancellationToken ct);
}
