using Motorix.BuildingBlocks.Api;

namespace Motorix.BuildingBlocks.Exceptions;

/// <summary>تثبيت استثناءات الحدود إلى (رمز موحد + حالة HTTP).</summary>
public static class ErrorMapper
{
    public static (ApiError Error, int StatusCode) Map(AppException exception) =>
        (new ApiError
        {
            Code = exception.Code,
            Message = exception.Message,
            Details = (exception as AppValidationException)?.Details,
        }, exception.StatusCode);

    public static (ApiError Error, int StatusCode) Map(Exception exception) =>
        exception is AppException app
            ? Map(app)
            : (new ApiError { Code = ErrorCodes.Internal, Message = "internal error" }, HttpStatus.Internal);
}
