namespace Caroteka.Api.Features.Characters;

public static class CharactersServiceCollectionExtensions
{
    public static IServiceCollection AddCharactersModule(this IServiceCollection services)
    {
        services.AddScoped<CharacterService>();
        return services;
    }
}
