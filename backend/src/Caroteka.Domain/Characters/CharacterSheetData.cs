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

    public bool Inspiration { get; set; }

    public ProficiencyLists Proficiencies { get; set; } = new();

    public List<string> Resistances { get; set; } = [];

    public List<string> Immunities { get; set; } = [];

    public List<string> Senses { get; set; } = [];

    public List<AttackEntry> Attacks { get; set; } = [];

    public string Notes { get; set; } = string.Empty;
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

    public int? MaxUses { get; set; }

    // Null means the resource does not recover on a rest (e.g. limited charges tracked by hand).
    public string? RecoveryType { get; set; }
}

public static class ResourceRecovery
{
    public const string ShortRest = "ShortRest";
    public const string LongRest = "LongRest";

    public static readonly IReadOnlyList<string> All = [ShortRest, LongRest];
}

public sealed class ProficiencyLists
{
    public List<string> Armor { get; set; } = [];

    public List<string> Weapons { get; set; } = [];

    public List<string> Tools { get; set; } = [];
}

public sealed class AttackEntry
{
    public string Name { get; set; } = string.Empty;

    public int AttackBonus { get; set; }

    public string Damage { get; set; } = string.Empty;

    public string DamageType { get; set; } = string.Empty;

    public string? Range { get; set; }

    public string? Notes { get; set; }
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
