using System.ComponentModel;
using System.Linq.Expressions;
using Caroteka.Api.Infrastructure.OpenApi;
using Caroteka.Domain.Compendium;

namespace Caroteka.Api.Features.Homebrew;

public sealed record CustomSpellDto
{
    // User-facing label required by the v1 contract; the database keeps the neutral Spell.CustomSource.
    public const string SourceLabel = "Vlastní";

    public required Guid Id { get; init; }

    public required string Name { get; init; }

    [Description("Always \"Vlastní\" for custom spells.")]
    public required string Source { get; init; }

    [Description("Always null for custom spells.")]
    public int? Page { get; init; }

    public required int Level { get; init; }

    public required string School { get; init; }

    public required string CastingTime { get; init; }

    public required string Range { get; init; }

    public required string Components { get; init; }

    public required string Duration { get; init; }

    public required string Classes { get; init; }

    public required bool IsRitual { get; init; }

    public required bool RequiresConcentration { get; init; }

    public string? DamageTypes { get; init; }

    public string? SavingThrow { get; init; }

    [Description("Markdown written by the user; render it with raw HTML disabled. Empty string when there is no text.")]
    public required string Description { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }

    // Rows written through the API always have UpdatedAt; the fallback only covers homebrew inserted by other means.
    internal static readonly Expression<Func<Spell, CustomSpellDto>> Projection = spell => new CustomSpellDto
    {
        Id = spell.Id,
        Name = spell.Name,
        Source = SourceLabel,
        Page = null,
        Level = spell.Level,
        School = spell.School,
        CastingTime = spell.CastingTime,
        Range = spell.Range,
        Components = spell.Components,
        Duration = spell.Duration,
        Classes = spell.ClassesDisplay ?? string.Empty,
        IsRitual = spell.IsRitual,
        RequiresConcentration = spell.RequiresConcentration,
        DamageTypes = spell.DamageTypesDisplay,
        SavingThrow = spell.SavingThrowDisplay,
        Description = spell.DescriptionMd ?? string.Empty,
        UpdatedAt = spell.UpdatedAt ?? DateTimeOffset.UnixEpoch,
    };

    internal static readonly Func<Spell, CustomSpellDto> FromSpell = Projection.Compile();
}

public sealed record SaveCustomSpellRequest
{
    public string Name { get; init; } = string.Empty;

    public int Level { get; init; }

    [Description("School of magic, case-insensitive; returned in the canonical form.")]
    [DocumentedValues("Abjuration", "Conjuration", "Divination", "Enchantment", "Evocation", "Illusion", "Necromancy", "Transmutation")]
    public string School { get; init; } = string.Empty;

    public string CastingTime { get; init; } = string.Empty;

    public string Range { get; init; } = string.Empty;

    public string Components { get; init; } = string.Empty;

    public string Duration { get; init; } = string.Empty;

    [Description("Free text, e.g. \"Kouzelník, Čaroděj\".")]
    public string? Classes { get; init; }

    public bool IsRitual { get; init; }

    public bool RequiresConcentration { get; init; }

    [Description("Free text, e.g. \"Oheň\".")]
    public string? DamageTypes { get; init; }

    [Description("Free text, e.g. \"Obratnost\".")]
    public string? SavingThrow { get; init; }

    [Description("Markdown; raw HTML is not rendered by clients.")]
    public string? Description { get; init; }

    internal CustomSpellContent ToContent() => new(
        Name,
        Level,
        School,
        CastingTime,
        Range,
        Components,
        Duration,
        Classes,
        IsRitual,
        RequiresConcentration,
        DamageTypes,
        SavingThrow,
        Description);
}
