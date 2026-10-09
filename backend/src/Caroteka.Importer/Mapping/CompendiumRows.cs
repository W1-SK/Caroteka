using Caroteka.Domain.Compendium;

namespace Caroteka.Importer.Mapping;

// Everything needed to create or update one compendium record. Rows are plain records so a Czech
// translation can reuse the English numeric columns and tokens with `with { ... }`.
internal interface ICompendiumRow
{
    CompendiumCategory Category { get; }

    CompendiumEntryHeader Header { get; }

    Guid Id => CompendiumId.Create(Category, Header.Key, Header.Language);

    ICompendiumRow WithHeader(CompendiumEntryHeader header);

    CompendiumEntry Create();

    void Update(CompendiumEntry existing);
}

internal sealed record SpellRow(
    CompendiumEntryHeader Header, int Level, string School, string SchoolToken, string CastingTime, string Range,
    string Components, string Duration, bool IsRitual, bool RequiresConcentration, IReadOnlyList<string> Classes,
    string? ClassesDisplay, IReadOnlyList<string> DamageTypes, string? DamageTypesDisplay,
    IReadOnlyList<string> SavingThrows, string? SavingThrowDisplay) : ICompendiumRow
{
    public CompendiumCategory Category => CompendiumCategory.Spell;

    public ICompendiumRow WithHeader(CompendiumEntryHeader header) => this with { Header = header };

    public CompendiumEntry Create() => new Spell(Header, Level, School, SchoolToken, CastingTime, Range, Components,
        Duration, IsRitual, RequiresConcentration, Classes, ClassesDisplay, DamageTypes, DamageTypesDisplay,
        SavingThrows, SavingThrowDisplay);

    public void Update(CompendiumEntry existing) => ((Spell)existing).Update(Header, Level, School, SchoolToken,
        CastingTime, Range, Components, Duration, IsRitual, RequiresConcentration, Classes, ClassesDisplay,
        DamageTypes, DamageTypesDisplay, SavingThrows, SavingThrowDisplay);
}

internal sealed record MonsterRow(
    CompendiumEntryHeader Header, string Size, string SizeToken, string Type, string TypeToken, string Alignment,
    string AlignmentToken, int ArmorClass, int HitPoints, string HitPointsFormula, string Speed,
    decimal? ChallengeRating, string? ChallengeRatingDisplay, AbilityScores AbilityScores, string? Senses,
    string? Languages) : ICompendiumRow
{
    public CompendiumCategory Category => CompendiumCategory.Monster;

    public ICompendiumRow WithHeader(CompendiumEntryHeader header) => this with { Header = header };

    public CompendiumEntry Create() => new Monster(Header, Size, SizeToken, Type, TypeToken, Alignment, AlignmentToken,
        ArmorClass, HitPoints, HitPointsFormula, Speed, ChallengeRating, ChallengeRatingDisplay, AbilityScores, Senses,
        Languages);

    public void Update(CompendiumEntry existing) => ((Monster)existing).Update(Header, Size, SizeToken, Type, TypeToken,
        Alignment, AlignmentToken, ArmorClass, HitPoints, HitPointsFormula, Speed, ChallengeRating,
        ChallengeRatingDisplay, AbilityScores, Senses, Languages);
}

internal sealed record ItemRow(
    CompendiumEntryHeader Header, string ItemType, string ItemTypeToken, string Rarity, string RarityToken,
    bool RequiresAttunement, string? AttunementRequirement, decimal? Weight, long? ValueInCopper, string? Damage,
    IReadOnlyList<string> Properties, string? PropertiesDisplay) : ICompendiumRow
{
    public CompendiumCategory Category => CompendiumCategory.Item;

    public ICompendiumRow WithHeader(CompendiumEntryHeader header) => this with { Header = header };

    public CompendiumEntry Create() => new Item(Header, ItemType, ItemTypeToken, Rarity, RarityToken,
        RequiresAttunement, AttunementRequirement, Weight, ValueInCopper, Damage, Properties, PropertiesDisplay);

    public void Update(CompendiumEntry existing) => ((Item)existing).Update(Header, ItemType, ItemTypeToken, Rarity,
        RarityToken, RequiresAttunement, AttunementRequirement, Weight, ValueInCopper, Damage, Properties,
        PropertiesDisplay);
}

internal sealed record ClassRow(
    CompendiumEntryHeader Header, string HitDie, string PrimaryAbility, IReadOnlyList<string> SavingThrows,
    string SavingThrowsDisplay, string? SpellcastingAbility) : ICompendiumRow
{
    public CompendiumCategory Category => CompendiumCategory.Class;

    public ICompendiumRow WithHeader(CompendiumEntryHeader header) => this with { Header = header };

    public CompendiumEntry Create() =>
        new CharacterClass(Header, HitDie, PrimaryAbility, SavingThrows, SavingThrowsDisplay, SpellcastingAbility);

    public void Update(CompendiumEntry existing) => ((CharacterClass)existing).Update(
        Header, HitDie, PrimaryAbility, SavingThrows, SavingThrowsDisplay, SpellcastingAbility);
}

internal sealed record RaceRow(CompendiumEntryHeader Header, string Size, string SizeToken, string Speed, string? AbilityBonuses)
    : ICompendiumRow
{
    public CompendiumCategory Category => CompendiumCategory.Race;

    public ICompendiumRow WithHeader(CompendiumEntryHeader header) => this with { Header = header };

    public CompendiumEntry Create() => new Race(Header, Size, SizeToken, Speed, AbilityBonuses);

    public void Update(CompendiumEntry existing) => ((Race)existing).Update(Header, Size, SizeToken, Speed, AbilityBonuses);
}

internal sealed record BackgroundRow(
    CompendiumEntryHeader Header, string? SkillProficiencies, string? ToolProficiencies, string? Languages) : ICompendiumRow
{
    public CompendiumCategory Category => CompendiumCategory.Background;

    public ICompendiumRow WithHeader(CompendiumEntryHeader header) => this with { Header = header };

    public CompendiumEntry Create() => new Background(Header, SkillProficiencies, ToolProficiencies, Languages);

    public void Update(CompendiumEntry existing) =>
        ((Background)existing).Update(Header, SkillProficiencies, ToolProficiencies, Languages);
}

internal sealed record FeatRow(CompendiumEntryHeader Header, string? FeatCategory, string? Prerequisite) : ICompendiumRow
{
    public CompendiumCategory Category => CompendiumCategory.Feat;

    public ICompendiumRow WithHeader(CompendiumEntryHeader header) => this with { Header = header };

    public CompendiumEntry Create() => new Feat(Header, FeatCategory, Prerequisite);

    public void Update(CompendiumEntry existing) => ((Feat)existing).Update(Header, FeatCategory, Prerequisite);
}

internal sealed record ConditionRow(CompendiumEntryHeader Header, string ConditionType, string ConditionTypeToken) : ICompendiumRow
{
    public CompendiumCategory Category => CompendiumCategory.Condition;

    public ICompendiumRow WithHeader(CompendiumEntryHeader header) => this with { Header = header };

    public CompendiumEntry Create() => new Condition(Header, ConditionType, ConditionTypeToken);

    public void Update(CompendiumEntry existing) => ((Condition)existing).Update(Header, ConditionType, ConditionTypeToken);
}

internal sealed record BookRow(
    CompendiumEntryHeader Header, string Code, string? BookGroup, DateOnly? Published, string? Author) : ICompendiumRow
{
    public CompendiumCategory Category => CompendiumCategory.Book;

    public ICompendiumRow WithHeader(CompendiumEntryHeader header) => this with { Header = header };

    public CompendiumEntry Create() => new Book(Header, Code, BookGroup, Published, Author);

    public void Update(CompendiumEntry existing) => ((Book)existing).Update(Header, Code, BookGroup, Published, Author);
}

internal sealed record AdventureRow(
    CompendiumEntryHeader Header, string Code, string? Storyline, int? MinLevel, int? MaxLevel, DateOnly? Published,
    string? Author) : ICompendiumRow
{
    public CompendiumCategory Category => CompendiumCategory.Adventure;

    public ICompendiumRow WithHeader(CompendiumEntryHeader header) => this with { Header = header };

    public CompendiumEntry Create() => new Adventure(Header, Code, Storyline, MinLevel, MaxLevel, Published, Author);

    public void Update(CompendiumEntry existing) =>
        ((Adventure)existing).Update(Header, Code, Storyline, MinLevel, MaxLevel, Published, Author);
}
