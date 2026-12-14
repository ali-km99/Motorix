namespace Motorix.BuildingBlocks.Exceptions;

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
