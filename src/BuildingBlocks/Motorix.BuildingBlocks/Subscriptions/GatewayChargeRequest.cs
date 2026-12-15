namespace Motorix.BuildingBlocks.Subscriptions;

/// <summary>طلب دفع عبر البوابة.</summary>
public sealed record GatewayChargeRequest(
    long InvoiceId,
    long TenantId,
    int Method,
    decimal Amount,
    string Currency,
    string? TransactionReference);
