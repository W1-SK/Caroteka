namespace Caroteka.Api.Features.Spellbooks;

public static class SpellbooksServiceCollectionExtensions
{
    public static IServiceCollection AddSpellbooksModule(this IServiceCollection services)
    {
        services.AddScoped<SpellbookService>();
        return services;
    }
}
