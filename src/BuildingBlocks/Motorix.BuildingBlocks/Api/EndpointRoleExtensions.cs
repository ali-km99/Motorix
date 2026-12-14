using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Exceptions;

namespace Motorix.BuildingBlocks.Api;

/// <summary>
/// حارس دور على نقطة النهاية (قرار 4 — ملحق 9): إدارة القائمة المرجعية للميزات للمالك فقط.
/// يرفض بـ 403 (ForbiddenException → ErrorMapper) إذا لم يكن الدور ضمن المسموح.
/// </summary>
public static class EndpointRoleExtensions
{
    public static RouteHandlerBuilder RequireRole(this RouteHandlerBuilder builder, params string[] roles) =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();
            EnsureRole(currentUser, roles);
            return await next(context);
        });

    /// <summary>يرفع ForbiddenException إذا لم يكن دور المستخدم ضمن المسموح.</summary>
    public static void EnsureRole(ICurrentUser currentUser, params string[] roles)
    {
        if (currentUser.Role is null || !roles.Contains(currentUser.Role))
        {
            throw new ForbiddenException("required role: " + string.Join("/", roles));
        }
    }
}
