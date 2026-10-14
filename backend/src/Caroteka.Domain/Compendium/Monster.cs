using System.Globalization;

namespace Caroteka.Domain.Compendium;

public sealed class Monster : CompendiumEntry
{
    public const decimal MaxChallengeRating = 30m;

    // Shown when a statblock has no fixed rating (summoned creatures scale with the spell level).
    public const string UnratedDisplay = "—";

    public static string FormatChallengeRating(decimal rating) => rating switch
    {
        0.125m => "1/8",
        0.25m => "1/4",
        0.5m => "1/2",
        _ => rating.ToString("0.###", CultureInfo.InvariantCulture),
    };

    private Monster()
    {
    }

    public Monster(
        CompendiumEntryHeader header,
        string size,
        string sizeToken,
        string type,
        string typeToken,
        string alignment,
        string alignmentToken,
        int armorClass,
        int hitPoints,
        string hitPointsFormula,
        string speed,
        decimal? challengeRating,
        string? challengeRatingDisplay,
        AbilityScores abilityScores,
        string? senses = null,
        string? languages = null)
        : base(CompendiumCategory.Monster, header) =>
        Apply(size, sizeToken, type, typeToken, alignment, alignmentToken, armorClass, hitPoints, hitPointsFormula,
            speed, challengeRating, challengeRatingDisplay, abilityScores, senses, languages);

    public string Size { get; private set; } = null!;

    public string SizeToken { get; private set; } = null!;

    public string Type { get; private set; } = null!;

    public string TypeToken { get; private set; } = null!;

    public string Alignment { get; private set; } = null!;

    public string AlignmentToken { get; private set; } = null!;

    public int ArmorClass { get; private set; }

    public int HitPoints { get; private set; }

    public string HitPointsFormula { get; private set; } = null!;

    public string Speed { get; private set; } = null!;

    public decimal? ChallengeRating { get; private set; }

    public string ChallengeRatingDisplay { get; private set; } = null!;

    public int Strength { get; private set; }

    public int Dexterity { get; private set; }

    public int Constitution { get; private set; }

    public int Intelligence { get; private set; }

    public int Wisdom { get; private set; }

    public int Charisma { get; private set; }

    public string? Senses { get; private set; }

    public string? Languages { get; private set; }

    public void Update(
        CompendiumEntryHeader header,
        string size,
        string sizeToken,
        string type,
        string typeToken,
        string alignment,
        string alignmentToken,
        int armorClass,
        int hitPoints,
        string hitPointsFormula,
        string speed,
        decimal? challengeRating,
        string? challengeRatingDisplay,
        AbilityScores abilityScores,
        string? senses = null,
        string? languages = null)
    {
        UpdateHeader(header);
        Apply(size, sizeToken, type, typeToken, alignment, alignmentToken, armorClass, hitPoints, hitPointsFormula,
            speed, challengeRating, challengeRatingDisplay, abilityScores, senses, languages);
    }

    private void Apply(
        string size,
        string sizeToken,
        string type,
        string typeToken,
        string alignment,
        string alignmentToken,
        int armorClass,
        int hitPoints,
        string hitPointsFormula,
        string speed,
        decimal? challengeRating,
        string? challengeRatingDisplay,
        AbilityScores abilityScores,
        string? senses,
        string? languages)
    {
        ArgumentNullException.ThrowIfNull(abilityScores);

        Size = Required(size, nameof(Size), 50);
        SizeToken = CompendiumTokens.NormalizeOne(sizeToken, nameof(SizeToken));
        Type = Required(type, nameof(Type), 100);
        TypeToken = CompendiumTokens.NormalizeOne(typeToken, nameof(TypeToken));
        Alignment = Required(alignment, nameof(Alignment), 100);
        AlignmentToken = CompendiumTokens.NormalizeOne(alignmentToken, nameof(AlignmentToken));
        ArmorClass = InRange(armorClass, nameof(ArmorClass), 0, 99);
        HitPoints = InRange(hitPoints, nameof(HitPoints), 0, 99_999);
        HitPointsFormula = Required(hitPointsFormula, nameof(HitPointsFormula));
        Speed = Required(speed, nameof(Speed));
        ChallengeRating = challengeRating is null or (>= 0m and <= MaxChallengeRating)
            ? challengeRating
            : throw new DomainException($"{nameof(ChallengeRating)} must be between 0 and {MaxChallengeRating}.");

        // A rated monster must say what its rating is; an unrated one may fall back to the placeholder.
        ChallengeRatingDisplay = challengeRating is null
            ? Optional(challengeRatingDisplay, nameof(ChallengeRatingDisplay), 20) ?? UnratedDisplay
            : Required(challengeRatingDisplay, nameof(ChallengeRatingDisplay), 20);
        Strength = abilityScores.Strength;
        Dexterity = abilityScores.Dexterity;
        Constitution = abilityScores.Constitution;
        Intelligence = abilityScores.Intelligence;
        Wisdom = abilityScores.Wisdom;
        Charisma = abilityScores.Charisma;
        Senses = Optional(senses, nameof(Senses));
        Languages = Optional(languages, nameof(Languages));
    }
}
