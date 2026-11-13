namespace Caroteka.Domain.Characters;

public sealed class Character
{
    public const int MinLevel = 1;
    public const int MaxLevel = 20;
    public const int NameMaxLength = 100;
    public const int ClassNameMaxLength = 64;
    public const int SubclassMaxLength = 64;
    public const int RaceNameMaxLength = 64;
    public const int SubraceNameMaxLength = 64;
    public const int BackgroundMaxLength = 64;
    public const int AlignmentMaxLength = 32;
    public const int HitDiceMaxLength = 32;

    private Character()
    {
    }

    public Guid Id { get; private set; }

    public Guid OwnerUserId { get; private set; }

    public Guid? CampaignId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string ClassName { get; private set; } = string.Empty;

    public string? Subclass { get; private set; }

    public string RaceName { get; private set; } = string.Empty;

    public string? SubraceName { get; private set; }

    public string Background { get; private set; } = string.Empty;

    public string Alignment { get; private set; } = string.Empty;

    public int Level { get; private set; } = MinLevel;

    public int ExperiencePoints { get; private set; }

    public int CurrentHitPoints { get; private set; }

    public int MaxHitPoints { get; private set; }

    public int TemporaryHitPoints { get; private set; }

    public int ArmorClass { get; private set; }

    public int Initiative { get; private set; }

    public int Speed { get; private set; } = 30;

    public string HitDice { get; private set; } = "1d8";

    public int HitDiceUsed { get; private set; }

    public AbilityScores AbilityScores { get; private set; } = new();

    public DeathSaves DeathSaves { get; private set; } = new();

    public bool IsPublic { get; private set; }

    public CharacterSheetData SheetData { get; private set; } = new();

    public InventoryData Inventory { get; private set; } = new();

    public SpellbookData Spellbook { get; private set; } = new();

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public int ProficiencyBonus => 2 + ((Level - 1) / 4);

    public static Character Create(
        Guid ownerUserId,
        string name,
        string className,
        string raceName,
        string? background,
        string? alignment,
        AbilityScores abilityScores,
        int maxHitPoints,
        DateTimeOffset createdAt,
        string? subclass = null,
        string? subraceName = null)
    {
        if (ownerUserId == Guid.Empty)
        {
            throw new DomainException("Character owner must be specified.");
        }

        if (maxHitPoints < 1)
        {
            throw new DomainException("Max hit points must be at least 1.");
        }

        ArgumentNullException.ThrowIfNull(abilityScores);

        var character = new Character
        {
            Id = Guid.CreateVersion7(),
            OwnerUserId = ownerUserId,
            Name = ValidateRequiredText(name, "Character name", NameMaxLength),
            ClassName = ValidateRequiredText(className, "Class name", ClassNameMaxLength),
            Subclass = NormalizeOptionalText(subclass, "Subclass", SubclassMaxLength),
            RaceName = ValidateRequiredText(raceName, "Race name", RaceNameMaxLength),
            SubraceName = NormalizeOptionalText(subraceName, "Subrace", SubraceNameMaxLength),
            Background = ValidateOptionalText(background, "Background", BackgroundMaxLength),
            Alignment = ValidateOptionalText(alignment, "Alignment", AlignmentMaxLength),
            Level = MinLevel,
            ExperiencePoints = 0,
            AbilityScores = abilityScores,
            MaxHitPoints = maxHitPoints,
            CurrentHitPoints = maxHitPoints,
            TemporaryHitPoints = 0,
            ArmorClass = 10,
            Initiative = abilityScores.DexterityModifier,
            Speed = 30,
            HitDice = "1d8",
            HitDiceUsed = 0,
            IsPublic = false,
            SheetData = new CharacterSheetData { SavingThrows = ClassSavingThrows.CreateFor(className) },
            Inventory = new InventoryData(),
            Spellbook = new SpellbookData(),
            DeathSaves = new DeathSaves(),
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
        };

        return character;
    }

    public void UpdateIdentity(
        string name,
        string? background,
        string? alignment,
        DateTimeOffset updatedAt,
        string? subclass = null,
        string? subraceName = null)
    {
        Name = ValidateRequiredText(name, "Character name", NameMaxLength);
        Background = ValidateOptionalText(background, "Background", BackgroundMaxLength);
        Alignment = ValidateOptionalText(alignment, "Alignment", AlignmentMaxLength);
        if (subclass is not null)
        {
            Subclass = NormalizeOptionalText(subclass, "Subclass", SubclassMaxLength);
        }

        if (subraceName is not null)
        {
            SubraceName = NormalizeOptionalText(subraceName, "Subrace", SubraceNameMaxLength);
        }

        UpdatedAt = updatedAt;
    }

    public void AssignToCampaign(Guid campaignId, DateTimeOffset updatedAt)
    {
        if (campaignId == Guid.Empty)
        {
            throw new DomainException("Campaign ID must not be empty.");
        }

        if (CampaignId is { } current && current != campaignId)
        {
            throw new DomainException("Character is already assigned to another campaign.");
        }

        CampaignId = campaignId;
        UpdatedAt = updatedAt;
    }

    public void RemoveFromCampaign(DateTimeOffset updatedAt)
    {
        CampaignId = null;
        UpdatedAt = updatedAt;
    }

    public void SetVisibility(bool isPublic, DateTimeOffset updatedAt)
    {
        IsPublic = isPublic;
        UpdatedAt = updatedAt;
    }

    public void LevelUp(int additionalMaxHitPoints, DateTimeOffset updatedAt)
    {
        if (Level >= MaxLevel)
        {
            throw new DomainException($"Character is already at maximum level {MaxLevel}.");
        }

        if (additionalMaxHitPoints < 1)
        {
            throw new DomainException("Additional max hit points on level-up must be at least 1.");
        }

        Level += 1;
        MaxHitPoints += additionalMaxHitPoints;
        CurrentHitPoints += additionalMaxHitPoints;
        UpdatedAt = updatedAt;
    }

    public void UpdateMechanics(
        int experiencePoints,
        int armorClass,
        int initiative,
        int speedFeet,
        string? hitDice,
        int? hitDiceUsed,
        DateTimeOffset updatedAt)
    {
        if (experiencePoints < 0)
        {
            throw new DomainException("Experience points cannot be negative.");
        }

        if (armorClass < 0)
        {
            throw new DomainException("Armor class cannot be negative.");
        }

        if (speedFeet < 0)
        {
            throw new DomainException("Speed cannot be negative.");
        }

        var normalizedHitDice = ValidateOptionalText(hitDice, "Hit dice", HitDiceMaxLength);
        var normalizedHitDiceUsed = hitDiceUsed is { } used ? ValidateHitDiceUsed(used) : HitDiceUsed;

        ExperiencePoints = experiencePoints;
        ArmorClass = armorClass;
        Initiative = initiative;
        Speed = speedFeet;
        HitDice = normalizedHitDice;
        HitDiceUsed = normalizedHitDiceUsed;
        UpdatedAt = updatedAt;
    }

    public void SetHitDiceUsed(int hitDiceUsed, DateTimeOffset updatedAt)
    {
        HitDiceUsed = ValidateHitDiceUsed(hitDiceUsed);
        UpdatedAt = updatedAt;
    }

    public void SetAbilityScores(
        int strength,
        int dexterity,
        int constitution,
        int intelligence,
        int wisdom,
        int charisma,
        DateTimeOffset updatedAt)
    {
        // Validate all six before touching the tracked owned instance so a rejected update leaves it intact.
        var validated = new AbilityScores(strength, dexterity, constitution, intelligence, wisdom, charisma);
        AbilityScores.SetStrength(validated.Strength);
        AbilityScores.SetDexterity(validated.Dexterity);
        AbilityScores.SetConstitution(validated.Constitution);
        AbilityScores.SetIntelligence(validated.Intelligence);
        AbilityScores.SetWisdom(validated.Wisdom);
        AbilityScores.SetCharisma(validated.Charisma);
        UpdatedAt = updatedAt;
    }

    public void ApplyDamage(int damageAmount, DateTimeOffset updatedAt)
    {
        if (damageAmount < 0)
        {
            throw new DomainException("Damage amount cannot be negative.");
        }

        var remaining = damageAmount;
        if (TemporaryHitPoints > 0)
        {
            var absorbed = Math.Min(TemporaryHitPoints, remaining);
            TemporaryHitPoints -= absorbed;
            remaining -= absorbed;
        }

        CurrentHitPoints = Math.Max(0, CurrentHitPoints - remaining);
        if (CurrentHitPoints == 0)
        {
            DeathSaves.Reset();
        }

        UpdatedAt = updatedAt;
    }

    public void Heal(int healAmount, DateTimeOffset updatedAt)
    {
        if (healAmount < 0)
        {
            throw new DomainException("Heal amount cannot be negative.");
        }

        var wasAtZero = CurrentHitPoints == 0;
        CurrentHitPoints = Math.Min(MaxHitPoints, CurrentHitPoints + healAmount);

        if (wasAtZero && CurrentHitPoints > 0)
        {
            DeathSaves.Reset();
        }

        UpdatedAt = updatedAt;
    }

    public void UpdateHitPoints(
        int currentHitPoints,
        int temporaryHitPoints,
        int? deathSaveSuccesses,
        int? deathSaveFailures,
        DateTimeOffset updatedAt)
    {
        if (currentHitPoints < 0)
        {
            throw new DomainException("Current hit points cannot be negative.");
        }

        if (temporaryHitPoints < 0)
        {
            throw new DomainException("Temporary hit points cannot be negative.");
        }

        var wasAtZero = CurrentHitPoints == 0;
        CurrentHitPoints = Math.Min(MaxHitPoints, currentHitPoints);
        TemporaryHitPoints = temporaryHitPoints;

        if (deathSaveSuccesses is not null || deathSaveFailures is not null)
        {
            DeathSaves.Set(
                deathSaveSuccesses ?? DeathSaves.Successes,
                deathSaveFailures ?? DeathSaves.Failures);
        }
        else if ((wasAtZero && CurrentHitPoints > 0) || CurrentHitPoints == 0)
        {
            DeathSaves.Reset();
        }

        UpdatedAt = updatedAt;
    }

    public void ReplaceSheetData(CharacterSheetData sheetData, DateTimeOffset updatedAt)
    {
        SheetData = sheetData ?? throw new ArgumentNullException(nameof(sheetData));
        UpdatedAt = updatedAt;
    }

    public void ReplaceInventory(InventoryData inventory, DateTimeOffset updatedAt)
    {
        Inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        UpdatedAt = updatedAt;
    }

    public void ReplaceSpellbook(SpellbookData spellbook, DateTimeOffset updatedAt)
    {
        Spellbook = spellbook ?? throw new ArgumentNullException(nameof(spellbook));
        UpdatedAt = updatedAt;
    }

    private int ValidateHitDiceUsed(int hitDiceUsed)
    {
        if (hitDiceUsed < 0 || hitDiceUsed > Level)
        {
            throw new DomainException($"Hit dice used must be between 0 and the character level ({Level}).");
        }

        return hitDiceUsed;
    }

    private static string ValidateRequiredText(string? value, string field, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException($"{field} must not be empty.");
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainException($"{field} must be at most {maxLength} characters long.");
        }

        return trimmed;
    }

    private static string ValidateOptionalText(string? value, string field, int maxLength)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length > maxLength)
        {
            throw new DomainException($"{field} must be at most {maxLength} characters long.");
        }

        return trimmed;
    }

    private static string? NormalizeOptionalText(string? value, string field, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainException($"{field} must be at most {maxLength} characters long.");
        }

        return trimmed;
    }
}
