using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Motorix.BuildingBlocks.Api;
using Motorix.Modules.Identity.Auth;
using Motorix.Modules.Identity.Dtos;
using Motorix.Modules.Identity.Management;
using Motorix.BuildingBlocks.Auth;

namespace Motorix.Modules.Identity.Endpoints;

/// <summary>
/// نقاط الهوية: /api/v1/auth/* (محمية بمعدل 10 طلبات/5 دقائق لكل IP) + /api/v1/users/*.
/// جميع الاستجابات في غلاف ApiResponse الموحّد.
/// </summary>
public static class IdentityEndpoints
{
    public static IEndpointRouteBuilder MapIdentityEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/v1/auth").RequireRateLimiting("auth");

        auth.MapPost("/register", async (RegisterRequest request, IAuthService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<TokenResponse>.Ok(await service.RegisterAsync(request, ct), ctx.TraceIdentifier)));

        auth.MapPost("/login", async (LoginRequest request, IAuthService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<TokenResponse>.Ok(await service.LoginAsync(request, ct), ctx.TraceIdentifier)));

        auth.MapPost("/refresh", async (RefreshRequest request, IAuthService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<TokenResponse>.Ok(await service.RefreshAsync(request, ct), ctx.TraceIdentifier)));

        auth.MapPost("/logout", async (IAuthService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.LogoutAsync(ct);
            return Results.Ok(ApiResponse<object>.Ok(new { loggedOut = true }, ctx.TraceIdentifier));
        }).RequireAuthorization();

        auth.MapPost("/change-password", async (ChangePasswordRequest request, IAuthService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.ChangePasswordAsync(request, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { changed = true }, ctx.TraceIdentifier));
        }).RequireAuthorization();

        auth.MapGet("/me", async (IAuthService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<MeResponse>.Ok(await service.MeAsync(ct), ctx.TraceIdentifier))).RequireAuthorization();

        auth.MapPost("/otp/request", async (OtpRequest request, IOtpService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.RequestAsync(request.Target, request.Type, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { sent = true }, ctx.TraceIdentifier));
        }).RequireAuthorization();

        auth.MapPost("/otp/verify", async (OtpVerifyRequest request, IOtpService service, HttpContext ctx, CancellationToken ct) =>
        {
            var valid = await service.VerifyAsync(request.Target, request.Type, request.Code, ct);
            return Results.Ok(ApiResponse<bool>.Ok(valid, ctx.TraceIdentifier));
        }).RequireAuthorization();

        var users = app.MapGroup("/api/v1/users").RequireAuthorization();

        users.MapGet(string.Empty, async (IUserService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<UserDto>>.Ok(await service.ListAsync(ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.UsersView);

        users.MapGet("/permissions", (HttpContext ctx) =>
            Results.Ok(ApiResponse<IReadOnlyList<string>>.Ok(
                PermissionCatalog.All.Select(p => p.Code).ToList(), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.UsersView);

        users.MapPost(string.Empty, async (CreateUserRequest request, IUserService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<UserDto>.Ok(await service.CreateAsync(request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.UsersManage);

        users.MapPut("/{id:long}", async (long id, UpdateUserRequest request, IUserService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<UserDto>.Ok(await service.UpdateAsync(id, request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.UsersManage);

        users.MapDelete("/{id:long}", async (long id, IUserService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.DeactivateAsync(id, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { deactivated = true }, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.UsersManage);

        return app;
    }
}
