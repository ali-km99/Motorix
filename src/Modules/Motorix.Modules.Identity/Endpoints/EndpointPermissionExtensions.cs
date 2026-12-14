using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Exceptions;

namespace Motorix.Modules.Identity.Endpoints;

/// <summary>فلتر صلاحية على نقطة النهاية — يرفض بـ 403 عبر ErrorMapper عند غياب الصلاحية.</summary>
public static class EndpointPermissionExtensions
{
    public static RouteHandlerBuilder RequirePermission(this RouteHandlerBuilder builder, string code) =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();
            if (!currentUser.HasPermission(code))
            {
                throw new ForbiddenException($"missing permission: {code}");
            }

            return await next(context);
        });
}
