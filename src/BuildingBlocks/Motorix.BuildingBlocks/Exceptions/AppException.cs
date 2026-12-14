using Motorix.BuildingBlocks.Api;

namespace Motorix.BuildingBlocks.Exceptions;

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
