using System.ComponentModel;
using Caroteka.Api.Infrastructure.OpenApi;
using Caroteka.Domain.Compendium;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace Caroteka.Api.Features.Compendium.Search;

public sealed record CompendiumFilterMetadataDto
{
    [Description("Collections, equal to their route segments.")]
    public required IReadOnlyList<string> Categories { get; init; }

    [Description("School filter tokens for /spells?school=.")]
    public required IReadOnlyList<string> SchoolsOfMagic { get; init; }

    [Description("Creature type filter tokens for /monsters?type=.")]
    public required IReadOnlyList<string> MonsterTypes { get; init; }

    [Description("Rarity filter tokens for /items?rarity=, from common to artifact.")]
    public required IReadOnlyList<string> ItemRarities { get; init; }

    public required IReadOnlyList<string> Sources { get; init; }

    [Description("Hit dice of the classes, e.g. d8.")]
    public required IReadOnlyList<string> HitDice { get; init; }

    [Description("Challenge ratings present in the data, ascending: 0, 1/8, 1/4, 1/2, 1, ... 30. Use with minCr/maxCr after converting fractions.")]
    public required IReadOnlyList<string> ChallengeRatings { get; init; }

    [Description("Display labels of the filter tokens in the requested language.")]
    public required CompendiumFilterLabelsDto Labels { get; init; }
}

public sealed record CompendiumFilterLabelsDto
{
    public required IReadOnlyDictionary<string, string> SchoolsOfMagic { get; init; }

    public required IReadOnlyDictionary<string, string> MonsterTypes { get; init; }

    public required IReadOnlyDictionary<string, string> ItemRarities { get; init; }
}

public sealed class SearchFiltersQuery
{
    [Description("Language of the labels: cs or en. Defaults to the server setting.")]
    [DocumentedValues(CompendiumLanguage.Czech, CompendiumLanguage.English)]
    public string? Language { get; set; }
}

public sealed class SearchFiltersQueryValidator : AbstractValidator<SearchFiltersQuery>
{
    public SearchFiltersQueryValidator() =>
        RuleFor(query => query.Language)
            .Must(CompendiumLanguage.IsSupported)
            .WithMessage($"'language' must be one of: {string.Join(", ", CompendiumLanguage.All)}.")
            .When(query => query.Language is not null);
}

public sealed class SearchFilters(CompendiumReader reader)
{
    public static readonly IReadOnlyList<string> Categories =
        ["spells", "monsters", "items", "classes", "races", "backgrounds", "feats", "conditions", "books", "adventures"];

    private static readonly string[] RarityOrder =
        ["none", "common", "uncommon", "rare", "very rare", "legendary", "artifact", "varies", "unknown", "unknown (magic)"];

    public async Task<CompendiumFilterMetadataDto> GetAsync(SearchFiltersQuery query, CancellationToken cancellationToken)
    {
        var language = reader.ResolveLanguage(query.Language);
        var db = reader.Db;

        var schools = await Labels(
            db.Spells.Where(spell => spell.OwnerUserId == null).Select(spell => new TokenDisplay { Language = spell.Language, Token = spell.SchoolToken, Display = spell.School }),
            language,
            cancellationToken);
        var types = await Labels(
            db.Monsters.Where(monster => monster.OwnerUserId == null).Select(monster => new TokenDisplay { Language = monster.Language, Token = monster.TypeToken, Display = monster.Type }),
            language,
            cancellationToken);
        var rarities = await Labels(
            db.Items.Where(item => item.OwnerUserId == null).Select(item => new TokenDisplay { Language = item.Language, Token = item.RarityToken, Display = item.Rarity }),
            language,
            cancellationToken);

        var sources = await db.CompendiumSearch.Where(entry => entry.OwnerUserId == null).Select(entry => entry.Source).Distinct().OrderBy(source => source).ToListAsync(cancellationToken);
        var hitDice = await db.Classes.Where(characterClass => characterClass.OwnerUserId == null).Select(characterClass => characterClass.HitDie).Distinct().ToListAsync(cancellationToken);
        var ratings = await db.Monsters
            .Where(monster => monster.OwnerUserId == null && monster.ChallengeRating != null)
            .Select(monster => monster.ChallengeRating!.Value)
            .Distinct()
            .OrderBy(rating => rating)
            .ToListAsync(cancellationToken);

        return new CompendiumFilterMetadataDto
        {
            Categories = Categories,
            SchoolsOfMagic = [.. schools.Keys.Order(StringComparer.Ordinal)],
            MonsterTypes = [.. types.Keys.Order(StringComparer.Ordinal)],
            ItemRarities = [.. rarities.Keys.OrderBy(RarityRank).ThenBy(token => token, StringComparer.Ordinal)],
            Sources = sources,
            HitDice = [.. hitDice.OrderBy(HitDieFaces).ThenBy(die => die, StringComparer.Ordinal)],
            ChallengeRatings = [.. ratings.Select(Monster.FormatChallengeRating)],
            Labels = new CompendiumFilterLabelsDto { SchoolsOfMagic = schools, MonsterTypes = types, ItemRarities = rarities },
        };
    }

    // The label of a token is its most common display value in the requested language, without parenthesised
    // detail ("Humanoid (goblinoid)" -> "Humanoid"); tokens without a translated record keep the English label.
    private static async Task<IReadOnlyDictionary<string, string>> Labels(
        IQueryable<TokenDisplay> entries,
        string language,
        CancellationToken cancellationToken)
    {
        var pairs = await entries
            .Where(entry => entry.Language == language || entry.Language == CompendiumLanguage.English)
            .GroupBy(entry => new { entry.Language, entry.Token, entry.Display })
            .Select(group => new { group.Key.Language, group.Key.Token, group.Key.Display, Count = group.Count() })
            .ToListAsync(cancellationToken);

        return pairs
            .Select(pair => (pair.Language, pair.Token, Label: StripDetail(pair.Display), pair.Count))
            .GroupBy(pair => pair.Token)
            .ToDictionary(
                group => group.Key,
                group => group
                    .OrderByDescending(pair => pair.Language == language)
                    .ThenByDescending(pair => group.Where(other => other.Language == pair.Language && other.Label == pair.Label).Sum(other => other.Count))
                    .ThenBy(pair => pair.Label, StringComparer.Ordinal)
                    .First().Label,
                StringComparer.Ordinal);
    }

    private sealed class TokenDisplay
    {
        public required string Language { get; init; }

        public required string Token { get; init; }

        public required string Display { get; init; }
    }

    private static string StripDetail(string display)
    {
        var detail = display.IndexOf(" (", StringComparison.Ordinal);
        return detail > 0 ? display[..detail] : display;
    }

    private static int RarityRank(string token)
    {
        var rank = Array.IndexOf(RarityOrder, token);
        return rank < 0 ? RarityOrder.Length : rank;
    }

    private static int HitDieFaces(string hitDie) =>
        int.TryParse(hitDie.AsSpan(1), System.Globalization.CultureInfo.InvariantCulture, out var faces) ? faces : int.MaxValue;
}

[Route(Prefix + "search/filters")]
[Tags("Search")]
public sealed class SearchFiltersController(SearchFilters filters) : CompendiumController
{
    [HttpGet(Name = "getSearchFilters")]
    [EndpointSummary("Values and labels for the compendium filters")]
    [OutputCache(PolicyName = CompendiumCaching.FiltersPolicy)]
    [ProducesResponseType<CompendiumFilterMetadataDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<CompendiumFilterMetadataDto> Get([FromQuery] SearchFiltersQuery query, CancellationToken cancellationToken)
    {
        var result = await filters.GetAsync(query, cancellationToken);

        // Personalised requests must never be marked shareable; see CompendiumCaching for the server-side half.
        if (!Request.Headers.ContainsKey(HeaderNames.Authorization))
        {
            Response.Headers.CacheControl = $"public, max-age={(int)CompendiumCaching.FiltersLifetime.TotalSeconds}";
            Response.Headers.Vary = HeaderNames.Authorization;
        }

        return result;
    }
}
