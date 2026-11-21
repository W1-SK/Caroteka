namespace Caroteka.Api.Features.Homebrew;

public static class HomebrewServiceCollectionExtensions
{
    public static IServiceCollection AddHomebrewModule(this IServiceCollection services)
    {
        services.AddScoped<CustomSpellService>();
        return services;
    }
}
