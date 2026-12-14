namespace Motorix.BuildingBlocks.Api;

/// <summary>رموز الأخطاء الموحدة (اتفاقية المرحلة 0 — تُوسَّع بالتدريج).</summary>
public static class ErrorCodes
{
    public const string ValidationError = "VALIDATION_ERROR";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string Forbidden = "FORBIDDEN";
    public const string NotFound = "NOT_FOUND";
    public const string Conflict = "CONFLICT";
    public const string IdempotencyConflict = "IDEMPOTENCY_CONFLICT";
    public const string PeriodClosed = "PERIOD_CLOSED";
    public const string InsufficientBalance = "INSUFFICIENT_BALANCE";
    public const string RateLimited = "RATE_LIMITED";
    public const string Internal = "INTERNAL_ERROR";
}
