using Caroteka.Api.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Caroteka.Api.Features.Identity;

public static class IdentityServiceCollectionExtensions
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<PasswordHashingGate>();
        services.AddSingleton<PasswordHasher>();
        services.AddSingleton<JwtTokenService>();
        services.AddSingleton<RefreshCookieOriginCheck>();
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
        services.AddScoped<IAccessPolicy, AccessPolicy>();

        services.AddScoped<Register>();
        services.AddScoped<Login>();
        services.AddScoped<Refresh>();
        services.AddScoped<Logout>();
        services.AddScoped<GetCurrentUserProfile>();
        services.AddScoped<UpdateProfile>();
        services.AddScoped<ChangePassword>();
        services.AddScoped<ChangeEmail>();
        services.AddScoped<AdminUsers>();

        services.AddSingleton<RefreshTokenCleanupService>();
        services.AddHostedService(provider => provider.GetRequiredService<RefreshTokenCleanupService>());

        return services;
    }
}
