using System.ComponentModel;

namespace Caroteka.Api.Features.Spellbooks;

public sealed record SpellbookDto
{
    public required Guid Id { get; init; }

    public required string Title { get; init; }

    public Guid? CharacterId { get; init; }

    [Description("Name of the linked character; null when the book is not linked to a character.")]
    public string? CharacterName { get; init; }

    [Description("Spells in the order they were saved, with name, level and school read from the compendium at request time.")]
    public required List<SpellbookSpellDto> Spells { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }
}

public sealed record SpellbookSpellDto
{
    public required Guid SpellId { get; init; }

    [Description("True for the current user's custom spell, false for an official compendium spell.")]
    public required bool IsCustom { get; init; }

    public required string Name { get; init; }

    public required int Level { get; init; }

    public required string School { get; init; }
}

public sealed record SaveSpellbookRequest
{
    public string Title { get; init; } = string.Empty;

    [Description("Optional; must be one of the current user's characters.")]
    public Guid? CharacterId { get; init; }

    [Description("The complete, ordered spell list. Each item may be a full SpellbookSpellDto, but only spellId is read.")]
    public List<SpellbookSpellReference> Spells { get; init; } = [];
}

[Description("A spell in a save request. isCustom, name, level and school are derived by the server and ignored if sent.")]
public sealed record SpellbookSpellReference
{
    [Description("Id of an official compendium spell or of one of the current user's custom spells.")]
    public Guid SpellId { get; init; }
}
