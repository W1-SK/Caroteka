namespace Caroteka.Domain.Characters;

public sealed class AbilityScores
{
    public const int MinScore = 1;
    public const int MaxScore = 30;

    public AbilityScores()
    {
        Strength = 10;
        Dexterity = 10;
        Constitution = 10;
        Intelligence = 10;
        Wisdom = 10;
        Charisma = 10;
    }

    public AbilityScores(int strength, int dexterity, int constitution, int intelligence, int wisdom, int charisma)
    {
        Strength = ValidateScore(strength, nameof(strength));
        Dexterity = ValidateScore(dexterity, nameof(dexterity));
        Constitution = ValidateScore(constitution, nameof(constitution));
        Intelligence = ValidateScore(intelligence, nameof(intelligence));
        Wisdom = ValidateScore(wisdom, nameof(wisdom));
        Charisma = ValidateScore(charisma, nameof(charisma));
    }

    public int Strength { get; private set; }

    public int Dexterity { get; private set; }

    public int Constitution { get; private set; }

    public int Intelligence { get; private set; }

    public int Wisdom { get; private set; }

    public int Charisma { get; private set; }

    public int StrengthModifier => GetModifier(Strength);

    public int DexterityModifier => GetModifier(Dexterity);

    public int ConstitutionModifier => GetModifier(Constitution);

    public int IntelligenceModifier => GetModifier(Intelligence);

    public int WisdomModifier => GetModifier(Wisdom);

    public int CharismaModifier => GetModifier(Charisma);

    public void SetStrength(int value) => Strength = ValidateScore(value, nameof(Strength));

    public void SetDexterity(int value) => Dexterity = ValidateScore(value, nameof(Dexterity));

    public void SetConstitution(int value) => Constitution = ValidateScore(value, nameof(Constitution));

    public void SetIntelligence(int value) => Intelligence = ValidateScore(value, nameof(Intelligence));

    public void SetWisdom(int value) => Wisdom = ValidateScore(value, nameof(Wisdom));

    public void SetCharisma(int value) => Charisma = ValidateScore(value, nameof(Charisma));

    public static int GetModifier(int score) => (int)Math.Floor((score - 10) / 2.0);

    private static int ValidateScore(int value, string name)
    {
        if (value is < MinScore or > MaxScore)
        {
            throw new DomainException($"{name} score must be between {MinScore} and {MaxScore}.");
        }

        return value;
    }
}
