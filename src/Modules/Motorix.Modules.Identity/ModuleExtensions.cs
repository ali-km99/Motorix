using Microsoft.Extensions.DependencyInjection;
using Motorix.Modules.Identity.Auth;
using Motorix.Modules.Identity.Management;

namespace Motorix.Modules.Identity;

/// <summary>تسجيل وحدة الهوية (المصادقة + المستخدمين).</summary>
public static class ModuleExtensions
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, JwtOptions jwtOptions)
    {
        services.AddSingleton(jwtOptions);
        services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<IMessageSender, ConsoleMessageSender>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IOtpService, OtpService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<Motorix.BuildingBlocks.Catalog.IShowroomReadModel, Motorix.Modules.Identity.Services.PublicShowroomDirectory>();
        return services;
    }
}
