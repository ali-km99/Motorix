namespace Motorix.BuildingBlocks.Subscriptions;

/// <summary>نتيجة الدفع عبر البوابة.</summary>
public sealed record GatewayChargeResult(bool Success, string? TransactionReference, string? FailureReason);
