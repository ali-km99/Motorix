using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Exceptions;

namespace Motorix.BuildingBlocks.Api;

/// <summary>فلتر صلاحية على نقطة النهاية — يرفض بـ 403 عبر ErrorMapper عند غياب الصلاحية.</summary>
public static class EndpointPermissionExtensions
{
    public static RouteHandlerBuilder RequirePermission(this RouteHandlerBuilder builder, string code) =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();
            EnsurePermission(currentUser, code);
            return await next(context);
        });

    /// <summary>يرفع ForbiddenException إذا غابت الصلاحية (Owner/PlatformAdmin يتجاوزان داخل HasPermission).</summary>
    public static void EnsurePermission(ICurrentUser currentUser, string code)
    {
        if (!currentUser.HasPermission(code))
        {
            throw new ForbiddenException($"missing permission: {code}");
        }
    }
}
