namespace Motorix.BuildingBlocks.Api;

/// <summary>غلاف استجابة API الموحد: { success, data, error, traceId }.</summary>
public sealed class ApiResponse<T>
{
    public bool Success { get; init; }

    public T? Data { get; init; }

    public ApiError? Error { get; init; }

    public string TraceId { get; init; } = string.Empty;

    public static ApiResponse<T> Ok(T data, string traceId) =>
        new() { Success = true, Data = data, TraceId = traceId };

    public static ApiResponse<T> Fail(ApiError error, string traceId) =>
        new() { Success = false, Error = error, TraceId = traceId };
}

/// <summary>خطأ موحد داخل الغلاف.</summary>
public sealed class ApiError
{
    public string Code { get; init; } = ErrorCodes.Internal;

    public string Message { get; init; } = string.Empty;

    public IReadOnlyDictionary<string, string[]>? Details { get; init; }
}
