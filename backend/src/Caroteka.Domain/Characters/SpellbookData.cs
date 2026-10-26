namespace Caroteka.Domain.Characters;

public sealed class SpellbookData
{
    public List<SpellEntry> KnownSpells { get; set; } = [];

    public List<SpellEntry> PreparedSpells { get; set; } = [];

    public List<SpellSlotLevel> SpellSlots { get; set; } = [];

    public string SpellcastingAbility { get; set; } = string.Empty;

    public int SpellSaveDcMiscModifier { get; set; }

    public int SpellAttackBonusMiscModifier { get; set; }

    public ConcentrationState? Concentration { get; set; }

    public int GetSpellSaveDc(int proficiencyBonus, int spellcastingAbilityModifier) =>
        8 + proficiencyBonus + spellcastingAbilityModifier + SpellSaveDcMiscModifier;

    public int GetSpellAttackBonus(int proficiencyBonus, int spellcastingAbilityModifier) =>
        proficiencyBonus + spellcastingAbilityModifier + SpellAttackBonusMiscModifier;

    public bool HasAvailableSlot(int minimumLevel) =>
        SpellSlots.Any(slot => slot.Level >= minimumLevel && slot.UsedSlots < slot.MaxSlots);

    public void StartConcentration(string spellName, DateTimeOffset startedAt)
    {
        if (string.IsNullOrWhiteSpace(spellName))
        {
            throw new DomainException("Concentrated spell name must not be empty.");
        }

        Concentration = new ConcentrationState
        {
            SpellName = spellName.Trim(),
            StartedAt = startedAt,
        };
    }

    public void BreakConcentration() => Concentration = null;
}

public sealed class SpellEntry
{
    public string Name { get; set; } = string.Empty;

    public int Level { get; set; }

    public string School { get; set; } = string.Empty;

    public bool IsRitual { get; set; }

    public bool RequiresConcentration { get; set; }

    public Guid? CompendiumSpellId { get; set; }
}

public sealed class SpellSlotLevel
{
    public int Level { get; set; }

    public int MaxSlots { get; set; }

    public int UsedSlots { get; set; }

    public int RemainingSlots => Math.Max(0, MaxSlots - UsedSlots);
}

public sealed class ConcentrationState
{
    public string SpellName { get; set; } = string.Empty;

    public DateTimeOffset StartedAt { get; set; }
}
