namespace Caroteka.Domain.Compendium;

public sealed class Monster : CompendiumEntry
{
    public const decimal MaxChallengeRating = 30m;

    private Monster()
    {
    }

    public Monster(
        CompendiumEntryHeader header,
        string size,
        string type,
        string alignment,
        int armorClass,
        int hitPoints,
        string hitPointsFormula,
        string speed,
        decimal challengeRating,
        string challengeRatingDisplay,
        AbilityScores abilityScores,
        string? senses = null,
        string? languages = null)
        : base(CompendiumCategory.Monster, header)
    {
        ArgumentNullException.ThrowIfNull(abilityScores);

        Size = Required(size, nameof(Size), 50);
        Type = Required(type, nameof(Type), 100);
        Alignment = Required(alignment, nameof(Alignment), 100);
        ArmorClass = InRange(armorClass, nameof(ArmorClass), 0, 99);
        HitPoints = InRange(hitPoints, nameof(HitPoints), 0, 99_999);
        HitPointsFormula = Required(hitPointsFormula, nameof(HitPointsFormula));
        Speed = Required(speed, nameof(Speed));
        ChallengeRating = challengeRating is >= 0m and <= MaxChallengeRating
            ? challengeRating
            : throw new DomainException($"{nameof(ChallengeRating)} must be between 0 and {MaxChallengeRating}.");
        ChallengeRatingDisplay = Required(challengeRatingDisplay, nameof(ChallengeRatingDisplay), 20);
        Strength = abilityScores.Strength;
        Dexterity = abilityScores.Dexterity;
        Constitution = abilityScores.Constitution;
        Intelligence = abilityScores.Intelligence;
        Wisdom = abilityScores.Wisdom;
        Charisma = abilityScores.Charisma;
        Senses = Optional(senses, nameof(Senses));
        Languages = Optional(languages, nameof(Languages));
    }

    public string Size { get; private set; } = null!;

    public string Type { get; private set; } = null!;

    public string Alignment { get; private set; } = null!;

    public int ArmorClass { get; private set; }

    public int HitPoints { get; private set; }

    public string HitPointsFormula { get; private set; } = null!;

    public string Speed { get; private set; } = null!;

    public decimal ChallengeRating { get; private set; }

    public string ChallengeRatingDisplay { get; private set; } = null!;

    public int Strength { get; private set; }

    public int Dexterity { get; private set; }

    public int Constitution { get; private set; }

    public int Intelligence { get; private set; }

    public int Wisdom { get; private set; }

    public int Charisma { get; private set; }

    public string? Senses { get; private set; }

    public string? Languages { get; private set; }
}
