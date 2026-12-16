using System.Text.Json;
using Microsoft.AspNetCore.Http;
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
        exception switch
        {
            AppException app => Map(app),
            BadHttpRequestException bad => (new ApiError { Code = ErrorCodes.ValidationError, Message = "invalid request body" }, bad.StatusCode), // ربط طلب فشل (JSON تالف)
            JsonException => (new ApiError { Code = ErrorCodes.ValidationError, Message = "invalid request body" }, HttpStatus.BadRequest),
            _ => (new ApiError { Code = ErrorCodes.Internal, Message = "internal error" }, HttpStatus.Internal),
        };
}
