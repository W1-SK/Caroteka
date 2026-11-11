using Caroteka.Api.Infrastructure.OpenApi;
using Caroteka.Domain.Characters;

namespace Caroteka.Api.Features.Characters;

public sealed record AbilityScoresDto
{
    public int Strength { get; init; }

    public int Dexterity { get; init; }

    public int Constitution { get; init; }

    public int Intelligence { get; init; }

    public int Wisdom { get; init; }

    public int Charisma { get; init; }
}

public sealed record DeathSavesDto
{
    public int Successes { get; init; }

    public int Failures { get; init; }
}

public sealed record SkillEntryDto
{
    public string Name { get; init; } = string.Empty;

    public bool IsProficient { get; init; }

    public bool HasExpertise { get; init; }

    public int MiscModifier { get; init; }
}

public sealed record SavingThrowEntryDto
{
    public string Ability { get; init; } = string.Empty;

    public bool IsProficient { get; init; }
}

public sealed record CharacterFeatureDto
{
    public string Name { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string Source { get; init; } = string.Empty;
}

public sealed record ActiveConditionDto
{
    public string Name { get; init; } = string.Empty;

    public string? Note { get; init; }
}

public sealed record CharacterResourceDto
{
    public int Current { get; init; }

    public int? Max { get; init; }

    [DocumentedValues(ResourceRecovery.ShortRest, ResourceRecovery.LongRest)]
    public string? ResetOn { get; init; }
}

public sealed record CharacterProficienciesDto
{
    public List<string> Armor { get; init; } = [];

    public List<string> Weapons { get; init; } = [];

    public List<string> Tools { get; init; } = [];
}

public sealed record CharacterAttackDto
{
    public string Name { get; init; } = string.Empty;

    public int AttackBonus { get; init; }

    public string Damage { get; init; } = string.Empty;

    public string DamageType { get; init; } = string.Empty;

    public string? Range { get; init; }

    public string? Notes { get; init; }
}

public sealed record CharacterSheetDataDto
{
    public List<SkillEntryDto> Skills { get; init; } = [];

    public List<SavingThrowEntryDto> SavingThrows { get; init; } = [];

    public List<string> Languages { get; init; } = [];

    public List<CharacterFeatureDto> Features { get; init; } = [];

    public List<ActiveConditionDto> ActiveConditions { get; init; } = [];

    public Dictionary<string, CharacterResourceDto> Resources { get; init; } = [];

    public bool Inspiration { get; init; }

    public CharacterProficienciesDto Proficiencies { get; init; } = new();

    public List<string> Resistances { get; init; } = [];

    public List<string> Immunities { get; init; } = [];

    public List<string> Senses { get; init; } = [];

    public List<CharacterAttackDto> Attacks { get; init; } = [];

    public string PersonalityTraits { get; init; } = string.Empty;

    public string Ideals { get; init; } = string.Empty;

    public string Bonds { get; init; } = string.Empty;

    public string Flaws { get; init; } = string.Empty;

    public string Appearance { get; init; } = string.Empty;

    public string Backstory { get; init; } = string.Empty;

    public string Notes { get; init; } = string.Empty;
}

public sealed class InventoryItemDto
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public string Name { get; set; } = string.Empty;

    [Obsolete("Deprecated alias for Name; scheduled for removal in Milestone 4.")]
    public string ItemName
    {
        get => Name;
        set => Name = value;
    }

    public int Quantity { get; init; } = 1;

    public decimal WeightPerUnit { get; set; }

    [Obsolete("Deprecated alias for WeightPerUnit; scheduled for removal in Milestone 4.")]
    public decimal Weight
    {
        get => WeightPerUnit;
        set => WeightPerUnit = value;
    }

    public bool IsEquipped { get; init; }

    public bool IsAttuned { get; init; }

    public Guid? CompendiumItemId { get; init; }

    public string? Description { get; set; }

    [Obsolete("Deprecated alias for Description; scheduled for removal in Milestone 4.")]
    public string? Notes
    {
        get => Description;
        set => Description = value;
    }
}

public sealed record InventoryDataDto
{
    public List<InventoryItemDto> Items { get; init; } = [];

    public int PlatinumPieces { get; init; }

    public int GoldPieces { get; init; }

    public int ElectrumPieces { get; init; }

    public int SilverPieces { get; init; }

    public int CopperPieces { get; init; }
}

public sealed record SpellEntryDto
{
    public string Name { get; init; } = string.Empty;

    public int Level { get; init; }

    public bool IsPrepared { get; init; }

    public string School { get; init; } = string.Empty;

    public bool IsRitual { get; init; }

    public bool RequiresConcentration { get; init; }

    public Guid? CompendiumSpellId { get; init; }
}

public sealed record SpellSlotEntryDto
{
    public int Level { get; init; }

    public int Total { get; init; }

    public int Used { get; init; }
}

public sealed record SpellbookDataDto
{
    public List<SpellEntryDto> Spells { get; init; } = [];

    public List<SpellSlotEntryDto> SpellSlots { get; init; } = [];

    public string SpellcastingAbility { get; init; } = string.Empty;

    public bool IsConcentrating { get; init; }

    public string? ConcentratingOnSpell { get; init; }
}

public sealed record CharacterListItemDto
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public required string ClassName { get; init; }

    public required string RaceName { get; init; }

    public required int Level { get; init; }

    public required int CurrentHitPoints { get; init; }

    public required int MaxHitPoints { get; init; }

    public Guid? CampaignId { get; init; }

    public required bool IsPublic { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }
}

public sealed record CharacterDetailDto
{
    public required Guid Id { get; init; }

    public required Guid OwnerUserId { get; init; }

    public Guid? CampaignId { get; init; }

    public required string Name { get; init; }

    public required string ClassName { get; init; }

    public string? Subclass { get; init; }

    public required string RaceName { get; init; }

    public string? SubraceName { get; init; }

    public required string Background { get; init; }

    public required string Alignment { get; init; }

    public required int Level { get; init; }

    public required int ExperiencePoints { get; init; }

    public required int CurrentHitPoints { get; init; }

    public required int MaxHitPoints { get; init; }

    public required int TemporaryHitPoints { get; init; }

    public required int ArmorClass { get; init; }

    public required int Initiative { get; init; }

    public required int Speed { get; init; }

    public required string HitDice { get; init; }

    public required int HitDiceUsed { get; init; }

    public required AbilityScoresDto AbilityScores { get; init; }

    public required DeathSavesDto DeathSaves { get; init; }

    public required bool IsPublic { get; init; }

    public required CharacterSheetDataDto SheetData { get; init; }

    public required InventoryDataDto Inventory { get; init; }

    public required SpellbookDataDto Spellbook { get; init; }

    public required int ProficiencyBonus { get; init; }

    [Obsolete("Deprecated alias for AbilityScores; scheduled for removal in Milestone 4.")]
    public AbilityScoresDto Stats => AbilityScores;

    [Obsolete("Deprecated alias for Spellbook; scheduled for removal in Milestone 4.")]
    public SpellbookDataDto Spells => Spellbook;

    [Obsolete("Deprecated alias for Subclass; scheduled for removal in Milestone 4.")]
    public string? SubclassName => Subclass;

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }
}

public sealed record CreateCharacterRequest
{
    public string Name { get; init; } = string.Empty;

    public string ClassName { get; init; } = string.Empty;

    public string? Subclass { get; init; }

    public string RaceName { get; init; } = string.Empty;

    public string? SubraceName { get; init; }

    public string Background { get; init; } = string.Empty;

    public string Alignment { get; init; } = string.Empty;

    public AbilityScoresDto AbilityScores { get; init; } = new();

    public int MaxHitPoints { get; init; }

    public Guid? CampaignId { get; init; }
}

public sealed record UpdateCharacterProfileRequest
{
    public string Name { get; init; } = string.Empty;

    public string? Subclass { get; init; }

    public string? SubraceName { get; init; }

    public string Background { get; init; } = string.Empty;

    public string Alignment { get; init; } = string.Empty;

    public bool IsPublic { get; init; }

    public CharacterSheetDataDto SheetData { get; init; } = new();

    public InventoryDataDto Inventory { get; init; } = new();

    public SpellbookDataDto Spellbook { get; init; } = new();
}

public sealed record LevelUpCharacterRequest
{
    public int AdditionalHitPoints { get; init; }
}

public sealed record UpdateCharacterMechanicsRequest
{
    public int ExperiencePoints { get; init; }

    public int ArmorClass { get; init; }

    public int Initiative { get; init; }

    public int Speed { get; init; }

    public string HitDice { get; init; } = string.Empty;

    // Optional so clients that predate the field keep working; null leaves the stored value unchanged.
    public int? HitDiceUsed { get; init; }
}

public sealed record UpdateHitPointsRequest
{
    public int CurrentHitPoints { get; init; }

    public int TemporaryHitPoints { get; init; }

    public DeathSavesDto? DeathSaves { get; init; }
}

internal static class CharacterMapping
{
    public static CharacterDetailDto ToDetailDto(Character character) => new()
    {
        Id = character.Id,
        OwnerUserId = character.OwnerUserId,
        CampaignId = character.CampaignId,
        Name = character.Name,
        ClassName = character.ClassName,
        Subclass = string.IsNullOrEmpty(character.Subclass) ? null : character.Subclass,
        RaceName = character.RaceName,
        SubraceName = string.IsNullOrEmpty(character.SubraceName) ? null : character.SubraceName,
        Background = character.Background,
        Alignment = character.Alignment,
        Level = character.Level,
        ExperiencePoints = character.ExperiencePoints,
        CurrentHitPoints = character.CurrentHitPoints,
        MaxHitPoints = character.MaxHitPoints,
        TemporaryHitPoints = character.TemporaryHitPoints,
        ArmorClass = character.ArmorClass,
        Initiative = character.Initiative,
        Speed = character.Speed,
        HitDice = character.HitDice,
        HitDiceUsed = character.HitDiceUsed,
        IsPublic = character.IsPublic,
        ProficiencyBonus = character.ProficiencyBonus,
        CreatedAt = character.CreatedAt,
        UpdatedAt = character.UpdatedAt,
        AbilityScores = new AbilityScoresDto
        {
            Strength = character.AbilityScores.Strength,
            Dexterity = character.AbilityScores.Dexterity,
            Constitution = character.AbilityScores.Constitution,
            Intelligence = character.AbilityScores.Intelligence,
            Wisdom = character.AbilityScores.Wisdom,
            Charisma = character.AbilityScores.Charisma,
        },
        DeathSaves = new DeathSavesDto
        {
            Successes = character.DeathSaves.Successes,
            Failures = character.DeathSaves.Failures,
        },
        SheetData = ToSheetDto(character.SheetData),
        Inventory = ToInventoryDto(character.Inventory),
        Spellbook = ToSpellbookDto(character.Spellbook),
    };

    public static CharacterSheetData ToSheetDomain(CharacterSheetDataDto dto) => new()
    {
        Languages = [.. dto.Languages],
        Skills = dto.Skills.Select(s => new SkillEntry
        {
            Name = s.Name,
            IsProficient = s.IsProficient,
            HasExpertise = s.HasExpertise,
            MiscModifier = s.MiscModifier,
        }).ToList(),
        SavingThrows = dto.SavingThrows.Select(s => new SavingThrowEntry
        {
            AbilityName = s.Ability,
            IsProficient = s.IsProficient,
        }).ToList(),
        FeaturesAndTraits = dto.Features.Select(f => new FeatureEntry
        {
            Name = f.Name,
            Description = f.Description,
            Source = f.Source,
        }).ToList(),
        Conditions = dto.ActiveConditions.Select(c => new ConditionEntry
        {
            Name = c.Name,
            Notes = c.Note,
        }).ToList(),
        Resources = dto.Resources.Select(kvp => new ResourceEntry
        {
            Name = kvp.Key,
            CurrentUses = kvp.Value.Current,
            MaxUses = kvp.Value.Max,
            RecoveryType = kvp.Value.ResetOn,
        }).ToList(),
        Personality = new PersonalityDetails
        {
            PersonalityTraits = dto.PersonalityTraits,
            Ideals = dto.Ideals,
            Bonds = dto.Bonds,
            Flaws = dto.Flaws,
            Appearance = dto.Appearance,
            Backstory = dto.Backstory,
        },
        Inspiration = dto.Inspiration,
        Proficiencies = new ProficiencyLists
        {
            Armor = [.. dto.Proficiencies.Armor],
            Weapons = [.. dto.Proficiencies.Weapons],
            Tools = [.. dto.Proficiencies.Tools],
        },
        Resistances = [.. dto.Resistances],
        Immunities = [.. dto.Immunities],
        Senses = [.. dto.Senses],
        Attacks = dto.Attacks.Select(a => new AttackEntry
        {
            Name = a.Name,
            AttackBonus = a.AttackBonus,
            Damage = a.Damage,
            DamageType = a.DamageType,
            Range = a.Range,
            Notes = a.Notes,
        }).ToList(),
        Notes = dto.Notes,
    };

    public static InventoryData ToInventoryDomain(InventoryDataDto dto) => new()
    {
        Currency = new CurrencyAmount
        {
            PlatinumPieces = dto.PlatinumPieces,
            GoldPieces = dto.GoldPieces,
            ElectrumPieces = dto.ElectrumPieces,
            SilverPieces = dto.SilverPieces,
            CopperPieces = dto.CopperPieces,
        },
        Items = dto.Items.Select(i => new InventoryItem
        {
            Id = i.Id == Guid.Empty ? Guid.CreateVersion7() : i.Id,
            Name = i.Name,
            Quantity = i.Quantity,
            Weight = i.WeightPerUnit,
            IsEquipped = i.IsEquipped,
            IsAttuned = i.IsAttuned,
            CompendiumItemId = i.CompendiumItemId,
            Description = i.Description ?? string.Empty,
        }).ToList(),
    };

    public static SpellbookData ToSpellbookDomain(SpellbookDataDto dto, DateTimeOffset now)
    {
        var spellbook = new SpellbookData
        {
            SpellcastingAbility = dto.SpellcastingAbility,
            SpellSlots = dto.SpellSlots.Select(s => new SpellSlotLevel
            {
                Level = s.Level,
                MaxSlots = s.Total,
                UsedSlots = s.Used,
            }).ToList(),
            KnownSpells = dto.Spells.Select(s => new SpellEntry
            {
                Name = s.Name,
                Level = s.Level,
                School = s.School,
                IsRitual = s.IsRitual,
                RequiresConcentration = s.RequiresConcentration,
                CompendiumSpellId = s.CompendiumSpellId,
            }).ToList(),
            PreparedSpells = dto.Spells.Where(s => s.IsPrepared).Select(s => new SpellEntry
            {
                Name = s.Name,
                Level = s.Level,
                School = s.School,
                IsRitual = s.IsRitual,
                RequiresConcentration = s.RequiresConcentration,
                CompendiumSpellId = s.CompendiumSpellId,
            }).ToList(),
        };

        if (dto.IsConcentrating && !string.IsNullOrWhiteSpace(dto.ConcentratingOnSpell))
        {
            spellbook.StartConcentration(dto.ConcentratingOnSpell, now);
        }

        return spellbook;
    }

    private static CharacterSheetDataDto ToSheetDto(CharacterSheetData s) => new()
    {
        Languages = [.. s.Languages],
        PersonalityTraits = s.Personality.PersonalityTraits,
        Ideals = s.Personality.Ideals,
        Bonds = s.Personality.Bonds,
        Flaws = s.Personality.Flaws,
        Appearance = s.Personality.Appearance,
        Backstory = s.Personality.Backstory,
        Notes = s.Notes,
        Inspiration = s.Inspiration,
        Proficiencies = new CharacterProficienciesDto
        {
            Armor = [.. s.Proficiencies.Armor],
            Weapons = [.. s.Proficiencies.Weapons],
            Tools = [.. s.Proficiencies.Tools],
        },
        Resistances = [.. s.Resistances],
        Immunities = [.. s.Immunities],
        Senses = [.. s.Senses],
        Attacks = s.Attacks.Select(a => new CharacterAttackDto
        {
            Name = a.Name,
            AttackBonus = a.AttackBonus,
            Damage = a.Damage,
            DamageType = a.DamageType,
            Range = a.Range,
            Notes = a.Notes,
        }).ToList(),
        Skills = s.Skills.Select(sk => new SkillEntryDto
        {
            Name = sk.Name,
            IsProficient = sk.IsProficient,
            HasExpertise = sk.HasExpertise,
            MiscModifier = sk.MiscModifier,
        }).ToList(),
        SavingThrows = s.SavingThrows.Select(st => new SavingThrowEntryDto
        {
            Ability = st.AbilityName,
            IsProficient = st.IsProficient,
        }).ToList(),
        Features = s.FeaturesAndTraits.Select(f => new CharacterFeatureDto
        {
            Name = f.Name,
            Description = f.Description,
            Source = f.Source,
        }).ToList(),
        ActiveConditions = s.Conditions.Select(c => new ActiveConditionDto
        {
            Name = c.Name,
            Note = c.Notes,
        }).ToList(),
        Resources = ToResourceDtos(s.Resources),
    };

    private static Dictionary<string, CharacterResourceDto> ToResourceDtos(List<ResourceEntry> resources)
    {
        // Last entry wins so a hand-edited row with a duplicate name cannot turn a read into a 500.
        var result = new Dictionary<string, CharacterResourceDto>(resources.Count, StringComparer.Ordinal);
        foreach (var resource in resources)
        {
            result[resource.Name] = new CharacterResourceDto
            {
                Current = resource.CurrentUses,
                Max = resource.MaxUses,
                ResetOn = resource.RecoveryType,
            };
        }

        return result;
    }

    private static InventoryDataDto ToInventoryDto(InventoryData inv) => new()
    {
        PlatinumPieces = inv.Currency.PlatinumPieces,
        GoldPieces = inv.Currency.GoldPieces,
        ElectrumPieces = inv.Currency.ElectrumPieces,
        SilverPieces = inv.Currency.SilverPieces,
        CopperPieces = inv.Currency.CopperPieces,
        Items = inv.Items.Select(i => new InventoryItemDto
        {
            Id = i.Id,
            Name = i.Name,
            Quantity = i.Quantity,
            WeightPerUnit = i.Weight,
            IsEquipped = i.IsEquipped,
            IsAttuned = i.IsAttuned,
            CompendiumItemId = i.CompendiumItemId,
            Description = i.Description,
        }).ToList(),
    };

    private static SpellbookDataDto ToSpellbookDto(SpellbookData sp)
    {
        var preparedSet = sp.PreparedSpells
            .Select(p => (p.Name, p.Level, p.CompendiumSpellId))
            .ToHashSet();

        return new SpellbookDataDto
        {
            SpellcastingAbility = sp.SpellcastingAbility,
            IsConcentrating = sp.Concentration is not null,
            ConcentratingOnSpell = sp.Concentration?.SpellName,
            SpellSlots = sp.SpellSlots.Select(sl => new SpellSlotEntryDto
            {
                Level = sl.Level,
                Total = sl.MaxSlots,
                Used = sl.UsedSlots,
            }).ToList(),
            Spells = sp.KnownSpells.Select(k => new SpellEntryDto
            {
                Name = k.Name,
                Level = k.Level,
                School = k.School,
                IsRitual = k.IsRitual,
                RequiresConcentration = k.RequiresConcentration,
                CompendiumSpellId = k.CompendiumSpellId,
                IsPrepared = preparedSet.Contains((k.Name, k.Level, k.CompendiumSpellId)),
            }).ToList(),
        };
    }
}
