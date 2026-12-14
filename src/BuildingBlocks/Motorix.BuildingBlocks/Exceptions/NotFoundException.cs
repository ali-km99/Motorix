using Motorix.BuildingBlocks.Api;

namespace Motorix.BuildingBlocks.Exceptions;

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message)
        : base(ErrorCodes.NotFound, HttpStatus.NotFound, message)
    {
    }
}
