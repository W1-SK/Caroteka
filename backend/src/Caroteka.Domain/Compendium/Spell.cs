namespace Caroteka.Domain.Compendium;

public sealed class Spell : CompendiumEntry
{
    public const int MinLevel = 0;
    public const int MaxLevel = 9;

    public const string CustomSource = "Homebrew";
    public const int CustomNameMaxLength = 80;
    public const int CustomTextMaxLength = 200;
    public const int CustomDescriptionMaxLength = 10_000;
    public const int MaxCustomSpellsPerUser = 500;

    private const string CustomKeyPrefix = "custom-";

    private Spell()
    {
    }

    private Spell(CompendiumEntryHeader header, Guid id)
        : base(header, id)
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

    // Set only for custom spells; official records carry no edit history.
    public DateTimeOffset? UpdatedAt { get; private set; }

    // The key is derived from the id rather than the name, so renaming a custom spell keeps its key.
    public static Spell CreateCustom(Guid id, Guid ownerUserId, string language, CustomSpellContent content, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(content);

        var key = CompendiumKey.ForHomebrew(CustomKeyPrefix + id.ToString("N"), ownerUserId);
        var spell = new Spell(CustomHeader(key, language, ownerUserId, content), id);
        spell.ApplyCustom(content, now);
        return spell;
    }

    public void UpdateCustom(CustomSpellContent content, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (OwnerUserId is not { } owner || ContentOrigin != ContentOrigin.Homebrew)
        {
            throw new DomainException("Only custom spells can be edited.");
        }

        UpdateHeader(CustomHeader(Key, Language, owner, content));
        ApplyCustom(content, now);
    }

    private static CompendiumEntryHeader CustomHeader(string key, string language, Guid ownerUserId, CustomSpellContent content) => new(
        key,
        language,
        Required(content.Name, nameof(Name), CustomNameMaxLength),
        OriginalName: null,
        CustomSource,
        Page: null,
        ContentOrigin.Homebrew,
        IsSrd: false,
        ownerUserId,
        DataJson: "{}");

    // Classes, damage types and saving throws are free text (often Czech), so the token arrays stay empty
    // instead of guessing: they only feed the public collection filters, which never list homebrew.
    private void ApplyCustom(CustomSpellContent content, DateTimeOffset now)
    {
        if (!SpellSchools.TryNormalize(content.School, out var school))
        {
            throw new DomainException($"School must be one of: {string.Join(", ", SpellSchools.All)}.");
        }

        Apply(
            content.Level,
            school,
            SpellSchools.Token(school),
            Required(content.CastingTime, nameof(CastingTime), CustomTextMaxLength),
            Required(content.Range, nameof(Range), CustomTextMaxLength),
            Required(content.Components, nameof(Components), CustomTextMaxLength),
            Required(content.Duration, nameof(Duration), CustomTextMaxLength),
            content.IsRitual,
            content.RequiresConcentration,
            classes: null,
            Optional(content.Classes, "Classes", CustomTextMaxLength),
            damageTypes: null,
            Optional(content.DamageTypes, "DamageTypes", CustomTextMaxLength),
            savingThrows: null,
            Optional(content.SavingThrow, "SavingThrow", CustomTextMaxLength));

        if (content.Description is { Length: > CustomDescriptionMaxLength })
        {
            throw new DomainException($"Description must be at most {CustomDescriptionMaxLength} characters long.");
        }

        SetDescription(content.Description);

        // timestamptz keeps microseconds; truncating here makes the value returned by a write equal to later reads.
        UpdatedAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }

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
