namespace Caroteka.Domain.Compendium;

public sealed class Condition : CompendiumEntry
{
    private Condition()
    {
    }

    public Condition(CompendiumEntryHeader header, string conditionType)
        : base(CompendiumCategory.Condition, header)
    {
        ConditionType = Required(conditionType, nameof(ConditionType), 50);
    }

    public string ConditionType { get; private set; } = null!;
}
