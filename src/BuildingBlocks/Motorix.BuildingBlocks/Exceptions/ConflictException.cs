using Motorix.BuildingBlocks.Api;

namespace Motorix.BuildingBlocks.Exceptions;

public sealed class ConflictException : AppException
{
    public ConflictException(string message, string code = ErrorCodes.Conflict)
        : base(code, HttpStatus.Conflict, message)
    {
    }
}
