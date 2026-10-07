namespace Caroteka.Domain.Compendium;

public sealed class Condition : CompendiumEntry
{
    private Condition()
    {
    }

    public Condition(CompendiumEntryHeader header, string conditionType, string conditionTypeToken)
        : base(CompendiumCategory.Condition, header) =>
        Apply(conditionType, conditionTypeToken);

    public string ConditionType { get; private set; } = null!;

    public string ConditionTypeToken { get; private set; } = null!;

    public void Update(CompendiumEntryHeader header, string conditionType, string conditionTypeToken)
    {
        UpdateHeader(header);
        Apply(conditionType, conditionTypeToken);
    }

    private void Apply(string conditionType, string conditionTypeToken)
    {
        ConditionType = Required(conditionType, nameof(ConditionType), 50);
        ConditionTypeToken = CompendiumTokens.NormalizeOne(conditionTypeToken, nameof(ConditionTypeToken));
    }
}
