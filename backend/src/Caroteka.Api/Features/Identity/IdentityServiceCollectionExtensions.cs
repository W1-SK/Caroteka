using Caroteka.Api.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Caroteka.Api.Features.Identity;

public static class IdentityServiceCollectionExtensions
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<PasswordHasher>();
        services.AddSingleton<JwtTokenService>();
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

        services.AddScoped<Register>();
        services.AddScoped<Login>();
        services.AddScoped<GetCurrentUserProfile>();

        return services;
    }
}
