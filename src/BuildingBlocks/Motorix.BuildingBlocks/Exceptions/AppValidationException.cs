using Motorix.BuildingBlocks.Api;

namespace Motorix.BuildingBlocks.Exceptions;

public sealed class AppValidationException : AppException
{
    public AppValidationException(string message, IReadOnlyDictionary<string, string[]>? details = null)
        : base(ErrorCodes.ValidationError, HttpStatus.BadRequest, message)
    {
        Details = details;
    }

    public IReadOnlyDictionary<string, string[]>? Details { get; }
}
