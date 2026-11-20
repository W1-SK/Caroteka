using Caroteka.Api.Features.Compendium.Adventures;
using Caroteka.Api.Features.Compendium.Backgrounds;
using Caroteka.Api.Features.Compendium.Books;
using Caroteka.Api.Features.Compendium.Classes;
using Caroteka.Api.Features.Compendium.Conditions;
using Caroteka.Api.Features.Compendium.Feats;
using Caroteka.Api.Features.Compendium.Items;
using Caroteka.Api.Features.Compendium.Monsters;
using Caroteka.Api.Features.Compendium.Races;
using Caroteka.Api.Features.Compendium.Search;
using Caroteka.Api.Features.Compendium.Spells;

namespace Caroteka.Api.Features.Compendium;

public static class CompendiumServiceCollectionExtensions
{
    public static IServiceCollection AddCompendium(this IServiceCollection services)
    {
        services.AddScoped<CompendiumReader>();
        services.AddScoped<CompendiumReferenceChecker>();
        services.AddScoped<SpellQueries>();
        services.AddScoped<MonsterQueries>();
        services.AddScoped<ItemQueries>();
        services.AddScoped<ClassQueries>();
        services.AddScoped<RaceQueries>();
        services.AddScoped<BackgroundQueries>();
        services.AddScoped<FeatQueries>();
        services.AddScoped<ConditionQueries>();
        services.AddScoped<BookQueries>();
        services.AddScoped<AdventureQueries>();
        services.AddScoped<QuickSearch>();
        services.AddScoped<SearchFilters>();
        services.AddCompendiumCaching();

        return services;
    }
}
