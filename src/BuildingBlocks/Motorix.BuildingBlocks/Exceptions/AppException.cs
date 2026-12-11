using Motorix.BuildingBlocks.Api;

namespace Motorix.BuildingBlocks.Exceptions;

/// <summary>استثناء التطبيق الأساسي — يحمل رمز الخطأ وحالة HTTP.</summary>
public class AppException : Exception
{
    public AppException(string code, int statusCode, string message)
        : base(message)
    {
        Code = code;
        StatusCode = statusCode;
    }

    public string Code { get; }

    public int StatusCode { get; }
}

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message)
        : base(ErrorCodes.NotFound, HttpStatus.NotFound, message)
    {
    }
}

public sealed class ConflictException : AppException
{
    public ConflictException(string message, string code = ErrorCodes.Conflict)
        : base(code, HttpStatus.Conflict, message)
    {
    }
}

public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string message)
        : base(ErrorCodes.Forbidden, HttpStatus.Forbidden, message)
    {
    }
}

public sealed class AppValidationException : AppException
{
    public AppValidationException(string message, IReadOnlyDictionary<string, string[]>? details = null)
        : base(ErrorCodes.ValidationError, HttpStatus.BadRequest, message)
    {
        Details = details;
    }

    public IReadOnlyDictionary<string, string[]>? Details { get; }
}

/// <summary>ثوابت حالات HTTP (بلا اعتماد على ASP.NET).</summary>
public static class HttpStatus
{
    public const int BadRequest = 400;
    public const int Unauthorized = 401;
    public const int Forbidden = 403;
    public const int NotFound = 404;
    public const int Conflict = 409;
    public const int TooManyRequests = 429;
    public const int Internal = 500;
}
