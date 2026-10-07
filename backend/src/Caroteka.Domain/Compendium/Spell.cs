namespace Caroteka.Domain.Compendium;

public sealed class Spell : CompendiumEntry
{
    public const int MinLevel = 0;
    public const int MaxLevel = 9;

    private Spell()
    {
    }

    public Spell(
        CompendiumEntryHeader header,
        int level,
        string school,
        string schoolToken,
        string castingTime,
        string range,
        string components,
        string duration,
        bool isRitual,
        bool requiresConcentration,
        IEnumerable<string>? classes = null,
        string? classesDisplay = null,
        IEnumerable<string>? damageTypes = null,
        string? damageTypesDisplay = null,
        IEnumerable<string>? savingThrows = null,
        string? savingThrowDisplay = null)
        : base(CompendiumCategory.Spell, header) =>
        Apply(level, school, schoolToken, castingTime, range, components, duration, isRitual, requiresConcentration,
            classes, classesDisplay, damageTypes, damageTypesDisplay, savingThrows, savingThrowDisplay);

    public int Level { get; private set; }

    public string School { get; private set; } = null!;

    public string SchoolToken { get; private set; } = null!;

    public string CastingTime { get; private set; } = null!;

    public string Range { get; private set; } = null!;

    public string Components { get; private set; } = null!;

    public string Duration { get; private set; } = null!;

    public bool IsRitual { get; private set; }

    public bool RequiresConcentration { get; private set; }

    public IReadOnlyList<string> Classes { get; private set; } = [];

    public string? ClassesDisplay { get; private set; }

    public IReadOnlyList<string> DamageTypes { get; private set; } = [];

    public string? DamageTypesDisplay { get; private set; }

    public IReadOnlyList<string> SavingThrows { get; private set; } = [];

    public string? SavingThrowDisplay { get; private set; }

    public void Update(
        CompendiumEntryHeader header,
        int level,
        string school,
        string schoolToken,
        string castingTime,
        string range,
        string components,
        string duration,
        bool isRitual,
        bool requiresConcentration,
        IEnumerable<string>? classes = null,
        string? classesDisplay = null,
        IEnumerable<string>? damageTypes = null,
        string? damageTypesDisplay = null,
        IEnumerable<string>? savingThrows = null,
        string? savingThrowDisplay = null)
    {
        UpdateHeader(header);
        Apply(level, school, schoolToken, castingTime, range, components, duration, isRitual, requiresConcentration,
            classes, classesDisplay, damageTypes, damageTypesDisplay, savingThrows, savingThrowDisplay);
    }

    private void Apply(
        int level,
        string school,
        string schoolToken,
        string castingTime,
        string range,
        string components,
        string duration,
        bool isRitual,
        bool requiresConcentration,
        IEnumerable<string>? classes,
        string? classesDisplay,
        IEnumerable<string>? damageTypes,
        string? damageTypesDisplay,
        IEnumerable<string>? savingThrows,
        string? savingThrowDisplay)
    {
        Level = InRange(level, nameof(Level), MinLevel, MaxLevel);
        School = Required(school, nameof(School), 50);
        SchoolToken = CompendiumTokens.NormalizeOne(schoolToken, nameof(SchoolToken));
        CastingTime = Required(castingTime, nameof(CastingTime));
        Range = Required(range, nameof(Range));
        Components = Required(components, nameof(Components));
        Duration = Required(duration, nameof(Duration));
        IsRitual = isRitual;
        RequiresConcentration = requiresConcentration;
        Classes = CompendiumTokens.Normalize(classes, nameof(Classes));
        ClassesDisplay = Optional(classesDisplay, nameof(ClassesDisplay));
        DamageTypes = CompendiumTokens.Normalize(damageTypes, nameof(DamageTypes));
        DamageTypesDisplay = Optional(damageTypesDisplay, nameof(DamageTypesDisplay));
        SavingThrows = CompendiumTokens.Normalize(savingThrows, nameof(SavingThrows));
        SavingThrowDisplay = Optional(savingThrowDisplay, nameof(SavingThrowDisplay));
    }
}
