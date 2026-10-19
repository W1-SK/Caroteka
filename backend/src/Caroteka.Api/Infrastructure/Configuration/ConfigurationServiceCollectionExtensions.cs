using Caroteka.Api.Features.Compendium;
using Caroteka.Api.Features.Identity;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Infrastructure.Configuration;

public static class ConfigurationServiceCollectionExtensions
{
    public static IServiceCollection AddValidatedOptions(this IServiceCollection services)
    {
        services.AddValidated<JwtOptions, JwtOptionsValidator>(JwtOptions.SectionName);
        services.AddValidated<DatabaseOptions, DatabaseOptionsValidator>(DatabaseOptions.SectionName);
        services.AddValidated<FrontendCorsOptions, FrontendCorsOptionsValidator>(FrontendCorsOptions.SectionName);
        services.AddValidated<ProxyOptions, ProxyOptionsValidator>(ProxyOptions.SectionName);
        services.AddValidated<RateLimitingOptions, RateLimitingOptionsValidator>(RateLimitingOptions.SectionName);
        services.AddValidated<CompendiumOptions, CompendiumOptionsValidator>(CompendiumOptions.SectionName);
        services.AddValidated<AuthOptions, AuthOptionsValidator>(AuthOptions.SectionName);

        return services;
    }

    private static void AddValidated<TOptions, TValidator>(this IServiceCollection services, string sectionName)
        where TOptions : class
        where TValidator : class, IValidateOptions<TOptions>
    {
        services.AddSingleton<IValidateOptions<TOptions>, TValidator>();
        services.AddOptions<TOptions>()
            .BindConfiguration(sectionName)
            .ValidateOnStart();
    }
}
