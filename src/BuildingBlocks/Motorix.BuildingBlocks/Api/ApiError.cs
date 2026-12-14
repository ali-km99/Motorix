namespace Motorix.BuildingBlocks.Api;

/// <summary>خطأ موحد داخل الغلاف.</summary>
public sealed class ApiError
{
    public string Code { get; init; } = ErrorCodes.Internal;

    public string Message { get; init; } = string.Empty;

    public IReadOnlyDictionary<string, string[]>? Details { get; init; }
}
