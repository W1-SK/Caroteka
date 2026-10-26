namespace Caroteka.Domain.Characters;

public sealed class CharacterSheetData
{
    public List<SkillEntry> Skills { get; set; } = [];

    public List<SavingThrowEntry> SavingThrows { get; set; } = [];

    public List<string> Languages { get; set; } = [];

    public List<FeatureEntry> FeaturesAndTraits { get; set; } = [];

    public List<ConditionEntry> Conditions { get; set; } = [];

    public List<ResourceEntry> Resources { get; set; } = [];

    public int PassivePerception { get; set; } = 10;

    public PersonalityDetails Personality { get; set; } = new();
}

public sealed class SkillEntry
{
    public string Name { get; set; } = string.Empty;

    public string AbilityName { get; set; } = string.Empty;

    public bool IsProficient { get; set; }

    public bool HasExpertise { get; set; }

    public int MiscModifier { get; set; }
}

public sealed class SavingThrowEntry
{
    public string AbilityName { get; set; } = string.Empty;

    public bool IsProficient { get; set; }

    public int MiscModifier { get; set; }
}

public sealed class FeatureEntry
{
    public string Name { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;
}

public sealed class ConditionEntry
{
    public string Name { get; set; } = string.Empty;

    public string? Notes { get; set; }

    public DateTimeOffset? AppliedAt { get; set; }
}

public sealed class ResourceEntry
{
    public string Name { get; set; } = string.Empty;

    public int CurrentUses { get; set; }

    public int MaxUses { get; set; }

    public string RecoveryType { get; set; } = "LongRest";
}

public sealed class PersonalityDetails
{
    public string Appearance { get; set; } = string.Empty;

    public string PersonalityTraits { get; set; } = string.Empty;

    public string Ideals { get; set; } = string.Empty;

    public string Bonds { get; set; } = string.Empty;

    public string Flaws { get; set; } = string.Empty;

    public string Backstory { get; set; } = string.Empty;
}
