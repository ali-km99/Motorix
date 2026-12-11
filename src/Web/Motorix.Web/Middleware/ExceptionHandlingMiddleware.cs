using System.Diagnostics;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Exceptions;

namespace Motorix.Web.Middleware;

/// <summary>الغلاف الموحد للأخطاء: كل استثناء ← ApiResponse برمز موحد (اتفاقية المرحلة 0).</summary>
public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            var (error, statusCode) = ErrorMapper.Map(ex);
            if (statusCode == HttpStatus.Internal)
            {
                _logger.LogError(ex, "Unhandled exception for {Path}", context.Request.Path);
            }
            else
            {
                _logger.LogWarning("App exception {Code} for {Path}: {Message}", error.Code, context.Request.Path, ex.Message);
            }

            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json";
            var body = ApiResponse<object>.Fail(error, Activity.Current?.Id ?? context.TraceIdentifier);
            await context.Response.WriteAsJsonAsync(body);
        }
    }
}
