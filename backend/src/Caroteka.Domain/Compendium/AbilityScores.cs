namespace Caroteka.Domain.Compendium;

public sealed record AbilityScores
{
    public const int Min = 1;
    public const int Max = 30;

    public AbilityScores(int strength, int dexterity, int constitution, int intelligence, int wisdom, int charisma)
    {
        Strength = Check(strength, nameof(Strength));
        Dexterity = Check(dexterity, nameof(Dexterity));
        Constitution = Check(constitution, nameof(Constitution));
        Intelligence = Check(intelligence, nameof(Intelligence));
        Wisdom = Check(wisdom, nameof(Wisdom));
        Charisma = Check(charisma, nameof(Charisma));
    }

    public int Strength { get; }

    public int Dexterity { get; }

    public int Constitution { get; }

    public int Intelligence { get; }

    public int Wisdom { get; }

    public int Charisma { get; }

    private static int Check(int value, string ability) =>
        value is >= Min and <= Max
            ? value
            : throw new DomainException($"{ability} must be between {Min} and {Max}.");
}
