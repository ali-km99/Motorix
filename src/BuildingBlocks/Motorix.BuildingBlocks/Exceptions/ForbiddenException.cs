using Motorix.BuildingBlocks.Api;

namespace Motorix.BuildingBlocks.Exceptions;

public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string message)
        : base(ErrorCodes.Forbidden, HttpStatus.Forbidden, message)
    {
    }
}
