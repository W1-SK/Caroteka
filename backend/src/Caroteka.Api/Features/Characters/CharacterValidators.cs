using System.Linq.Expressions;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain.Characters;
using FluentValidation;

namespace Caroteka.Api.Features.Characters;

public sealed class CharactersQuery : PageQuery
{
    public string? Search { get; set; }
}

public sealed class CharactersQueryValidator : AbstractValidator<CharactersQuery>
{
    private static readonly string[] AllowedSortFields = ["updatedAt", "createdAt", "name", "level"];

    public CharactersQueryValidator()
    {
        Include(new PageQueryValidator());

        RuleFor(q => q.Search)
            .MaximumLength(100)
            .When(q => q.Search is not null);

        RuleFor(q => q.SortBy)
            .Must(sortBy => AllowedSortFields.Contains(sortBy!, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"'sortBy' must be one of: {string.Join(", ", AllowedSortFields)}.")
            .When(q => !string.IsNullOrWhiteSpace(q.SortBy));
    }
}

public sealed class AbilityScoresDtoValidator : AbstractValidator<AbilityScoresDto>
{
    public AbilityScoresDtoValidator()
    {
        RuleFor(a => a.Strength).InclusiveBetween(AbilityScores.MinScore, AbilityScores.MaxScore);
        RuleFor(a => a.Dexterity).InclusiveBetween(AbilityScores.MinScore, AbilityScores.MaxScore);
        RuleFor(a => a.Constitution).InclusiveBetween(AbilityScores.MinScore, AbilityScores.MaxScore);
        RuleFor(a => a.Intelligence).InclusiveBetween(AbilityScores.MinScore, AbilityScores.MaxScore);
        RuleFor(a => a.Wisdom).InclusiveBetween(AbilityScores.MinScore, AbilityScores.MaxScore);
        RuleFor(a => a.Charisma).InclusiveBetween(AbilityScores.MinScore, AbilityScores.MaxScore);
    }
}

public sealed class CreateCharacterRequestValidator : AbstractValidator<CreateCharacterRequest>
{
    public CreateCharacterRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(Character.NameMaxLength);
        RuleFor(r => r.ClassName).NotEmpty().MaximumLength(Character.ClassNameMaxLength);
        RuleFor(r => r.Subclass).MaximumLength(Character.SubclassMaxLength).When(r => r.Subclass is not null);
        RuleFor(r => r.RaceName).NotEmpty().MaximumLength(Character.RaceNameMaxLength);
        RuleFor(r => r.SubraceName).MaximumLength(Character.SubraceNameMaxLength).When(r => r.SubraceName is not null);
        RuleFor(r => r.Background).MaximumLength(Character.BackgroundMaxLength);
        RuleFor(r => r.Alignment).MaximumLength(Character.AlignmentMaxLength);
        RuleFor(r => r.AbilityScores).NotNull().SetValidator(new AbilityScoresDtoValidator());
        RuleFor(r => r.MaxHitPoints).InclusiveBetween(1, 2000);
        RuleFor(r => r.CampaignId).Must(id => id != Guid.Empty).When(r => r.CampaignId.HasValue)
            .WithMessage("CampaignId must be a valid non-empty GUID.");
    }
}

public sealed class UpdateCharacterProfileRequestValidator : AbstractValidator<UpdateCharacterProfileRequest>
{
    public UpdateCharacterProfileRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(Character.NameMaxLength);
        RuleFor(r => r.Subclass).MaximumLength(Character.SubclassMaxLength).When(r => r.Subclass is not null);
        RuleFor(r => r.SubraceName).MaximumLength(Character.SubraceNameMaxLength).When(r => r.SubraceName is not null);
        RuleFor(r => r.Background).MaximumLength(Character.BackgroundMaxLength);
        RuleFor(r => r.Alignment).MaximumLength(Character.AlignmentMaxLength);
        RuleFor(r => r.SheetData).NotNull().SetValidator(new CharacterSheetDataDtoValidator());
        RuleFor(r => r.Inventory).NotNull().SetValidator(new InventoryDataDtoValidator());
        RuleFor(r => r.Spellbook).NotNull().SetValidator(new SpellbookDataDtoValidator());
    }
}

public sealed class CharacterSheetDataDtoValidator : AbstractValidator<CharacterSheetDataDto>
{
    public const int MaxListEntries = 50;
    public const int ShortTextMaxLength = 200;
    public const int LongTextMaxLength = 10_000;
    public const int MaxResourceUses = 1000;

    public CharacterSheetDataDtoValidator()
    {
        RuleFor(s => s.Skills).NotNull();
        RuleFor(s => s.Skills).Must(x => x.Count <= 50).When(s => s.Skills is not null)
            .WithMessage("Skills list may contain at most 50 entries.");
        RuleForEach(s => s.Skills).NotNull().ChildRules(sk => sk.RuleFor(i => i.Name).NotEmpty().MaximumLength(64));

        RuleFor(s => s.SavingThrows).NotNull();
        RuleFor(s => s.SavingThrows).Must(x => x.Count <= 10).When(s => s.SavingThrows is not null)
            .WithMessage("SavingThrows list may contain at most 10 entries.");
        RuleForEach(s => s.SavingThrows).NotNull().ChildRules(st => st.RuleFor(i => i.Ability).NotEmpty().MaximumLength(32));

        RuleFor(s => s.Languages).NotNull();
        RuleFor(s => s.Languages).Must(x => x.Count <= 50).When(s => s.Languages is not null)
            .WithMessage("Languages list may contain at most 50 entries.");
        RuleForEach(s => s.Languages).NotEmpty().MaximumLength(64);

        RuleFor(s => s.Features).NotNull();
        RuleFor(s => s.Features).Must(x => x.Count <= 200).When(s => s.Features is not null)
            .WithMessage("Features list may contain at most 200 entries.");
        RuleForEach(s => s.Features).NotNull().ChildRules(f =>
        {
            f.RuleFor(i => i.Name).NotEmpty().MaximumLength(128);
            f.RuleFor(i => i.Description).MaximumLength(4000);
            f.RuleFor(i => i.Source).MaximumLength(64);
        });

        RuleFor(s => s.ActiveConditions).NotNull();
        RuleFor(s => s.ActiveConditions).Must(x => x.Count <= 50).When(s => s.ActiveConditions is not null)
            .WithMessage("ActiveConditions list may contain at most 50 entries.");
        RuleForEach(s => s.ActiveConditions).NotNull().ChildRules(c =>
        {
            c.RuleFor(i => i.Name).NotEmpty().MaximumLength(64);
            c.RuleFor(i => i.Note).MaximumLength(256).When(i => i.Note is not null);
        });

        RuleFor(s => s.Resources).NotNull();
        RuleFor(s => s.Resources)
            .Must(x => x.Count <= MaxListEntries && x.Keys.All(k => !string.IsNullOrWhiteSpace(k) && k.Length <= 64))
            .When(s => s.Resources is not null)
            .WithMessage($"Resources may contain at most {MaxListEntries} entries with non-empty names up to 64 characters.");
        RuleFor(s => s.Resources).Custom(ValidateResources).When(s => s.Resources is not null);

        RuleFor(s => s.Proficiencies).NotNull().SetValidator(new CharacterProficienciesDtoValidator());
        this.RuleForShortTextList(s => s.Resistances);
        this.RuleForShortTextList(s => s.Immunities);
        this.RuleForShortTextList(s => s.Senses);

        RuleFor(s => s.Attacks).NotNull();
        RuleFor(s => s.Attacks).Must(x => x.Count <= MaxListEntries).When(s => s.Attacks is not null)
            .WithMessage($"Attacks list may contain at most {MaxListEntries} entries.");
        RuleForEach(s => s.Attacks).NotNull().ChildRules(a =>
        {
            a.RuleFor(i => i.Name).NotEmpty().MaximumLength(ShortTextMaxLength);
            a.RuleFor(i => i.AttackBonus).InclusiveBetween(-20, 50);
            a.RuleFor(i => i.Damage).NotNull().MaximumLength(ShortTextMaxLength);
            a.RuleFor(i => i.DamageType).NotNull().MaximumLength(ShortTextMaxLength);
            a.RuleFor(i => i.Range).MaximumLength(ShortTextMaxLength).When(i => i.Range is not null);
            a.RuleFor(i => i.Notes).MaximumLength(ShortTextMaxLength).When(i => i.Notes is not null);
        });

        RuleFor(s => s.PersonalityTraits).NotNull().MaximumLength(2000);
        RuleFor(s => s.Ideals).NotNull().MaximumLength(2000);
        RuleFor(s => s.Bonds).NotNull().MaximumLength(2000);
        RuleFor(s => s.Flaws).NotNull().MaximumLength(2000);
        RuleFor(s => s.Appearance).NotNull().MaximumLength(LongTextMaxLength);
        RuleFor(s => s.Backstory).NotNull().MaximumLength(LongTextMaxLength);
        RuleFor(s => s.Notes).NotNull().MaximumLength(LongTextMaxLength);
    }


    // Keys are free-form resource names, so failures are reported per key rather than by list index.
    // AddFailure prepends the parent chain (e.g. "SheetData."), so the path starts at this property.
    private static void ValidateResources(Dictionary<string, CharacterResourceDto> resources, ValidationContext<CharacterSheetDataDto> context)
    {
        foreach (var (key, resource) in resources)
        {
            var path = $"{nameof(CharacterSheetDataDto.Resources)}[{key}]";
            if (resource is null)
            {
                context.AddFailure(path, "Resource must not be null.");
                continue;
            }

            if (resource.Current is < 0 or > MaxResourceUses)
            {
                context.AddFailure($"{path}.Current", $"Current uses must be between 0 and {MaxResourceUses}.");
            }

            if (resource.Max is { } max && (max < resource.Current || max > MaxResourceUses))
            {
                context.AddFailure($"{path}.Max", $"Max uses must be at least the current uses and at most {MaxResourceUses}.");
            }

            if (resource.ResetOn is not null && !ResourceRecovery.All.Contains(resource.ResetOn, StringComparer.Ordinal))
            {
                context.AddFailure($"{path}.ResetOn", $"ResetOn must be one of: {string.Join(", ", ResourceRecovery.All)}, or null.");
            }
        }
    }
}

public sealed class CharacterProficienciesDtoValidator : AbstractValidator<CharacterProficienciesDto>
{
    public CharacterProficienciesDtoValidator()
    {
        this.RuleForShortTextList(p => p.Armor);
        this.RuleForShortTextList(p => p.Weapons);
        this.RuleForShortTextList(p => p.Tools);
    }
}

internal static class SheetListRules
{
    public static void RuleForShortTextList<T>(this AbstractValidator<T> validator, Expression<Func<T, IEnumerable<string>>> list)
    {
        validator.RuleFor(list).NotNull();
        validator.RuleFor(list)
            .Must(x => x is null || x.Count() <= CharacterSheetDataDtoValidator.MaxListEntries)
            .WithMessage($"'{{PropertyName}}' may contain at most {CharacterSheetDataDtoValidator.MaxListEntries} entries.");
        validator.RuleForEach(list).NotEmpty().MaximumLength(CharacterSheetDataDtoValidator.ShortTextMaxLength);
    }
}

public sealed class InventoryDataDtoValidator : AbstractValidator<InventoryDataDto>
{
    public InventoryDataDtoValidator()
    {
        RuleFor(i => i.Items).NotNull();
        RuleFor(i => i.Items).Must(x => x.Count <= 200).When(i => i.Items is not null)
            .WithMessage("Inventory may contain at most 200 items.");
        RuleFor(i => i.PlatinumPieces).GreaterThanOrEqualTo(0);
        RuleFor(i => i.GoldPieces).GreaterThanOrEqualTo(0);
        RuleFor(i => i.ElectrumPieces).GreaterThanOrEqualTo(0);
        RuleFor(i => i.SilverPieces).GreaterThanOrEqualTo(0);
        RuleFor(i => i.CopperPieces).GreaterThanOrEqualTo(0);

        RuleForEach(i => i.Items).NotNull().ChildRules(item =>
        {
            item.RuleFor(x => x.Name).NotEmpty().MaximumLength(128);
            item.RuleFor(x => x.Quantity).InclusiveBetween(0, 100000);
            item.RuleFor(x => x.WeightPerUnit).InclusiveBetween(0m, 10000m);
            item.RuleFor(x => x.Description).MaximumLength(1000).When(x => x.Description is not null);
            item.RuleFor(x => x.CompendiumItemId)
                .Must(id => id != Guid.Empty)
                .When(x => x.CompendiumItemId.HasValue)
                .WithMessage("CompendiumItemId must be a valid non-empty GUID.");
        });

        // Item ids identify rows for the frontend; a duplicate would make edits and removals hit the wrong item.
        RuleFor(i => i.Items).Custom((items, context) =>
        {
            var seen = new HashSet<Guid>();
            for (var index = 0; index < items.Count; index++)
            {
                if (items[index] is { } item && item.Id != Guid.Empty && !seen.Add(item.Id))
                {
                    context.AddFailure($"{nameof(InventoryDataDto.Items)}[{index}].{nameof(InventoryItemDto.Id)}", "Inventory item ids must be unique.");
                }
            }
        }).When(i => i.Items is not null);
    }
}

public sealed class SpellbookDataDtoValidator : AbstractValidator<SpellbookDataDto>
{
    public SpellbookDataDtoValidator()
    {
        RuleFor(s => s.Spells).NotNull();
        RuleFor(s => s.Spells).Must(x => x.Count <= 200).When(s => s.Spells is not null)
            .WithMessage("Spellbook may contain at most 200 spells.");
        RuleFor(s => s.SpellSlots).NotNull();
        RuleFor(s => s.SpellSlots).Must(x => x.Count <= 20).When(s => s.SpellSlots is not null)
            .WithMessage("SpellSlots may contain at most 20 entries.");
        RuleFor(s => s.SpellcastingAbility).NotNull().MaximumLength(32);
        RuleFor(s => s.ConcentratingOnSpell).MaximumLength(128).When(s => s.ConcentratingOnSpell is not null);

        RuleForEach(s => s.Spells).NotNull().ChildRules(spell =>
        {
            spell.RuleFor(x => x.Name).NotEmpty().MaximumLength(128);
            spell.RuleFor(x => x.Level).InclusiveBetween(0, 9);
            spell.RuleFor(x => x.School).MaximumLength(64);
            spell.RuleFor(x => x.CompendiumSpellId)
                .Must(id => id != Guid.Empty)
                .When(x => x.CompendiumSpellId.HasValue)
                .WithMessage("CompendiumSpellId must be a valid non-empty GUID.");
        });

        RuleForEach(s => s.SpellSlots).NotNull().ChildRules(slot =>
        {
            slot.RuleFor(x => x.Level).InclusiveBetween(1, 9);
            slot.RuleFor(x => x.Total).InclusiveBetween(0, 20);
            slot.RuleFor(x => x.Used).InclusiveBetween(0, 20);
            slot.RuleFor(x => x.Used).LessThanOrEqualTo(x => x.Total).WithMessage("'Used' must not exceed 'Total'.");
        });
    }
}

public sealed class LevelUpCharacterRequestValidator : AbstractValidator<LevelUpCharacterRequest>
{
    public LevelUpCharacterRequestValidator()
    {
        RuleFor(r => r.AdditionalHitPoints).InclusiveBetween(1, 100);
    }
}

public sealed class UpdateCharacterMechanicsRequestValidator : AbstractValidator<UpdateCharacterMechanicsRequest>
{
    public UpdateCharacterMechanicsRequestValidator()
    {
        RuleFor(r => r.ExperiencePoints).GreaterThanOrEqualTo(0);
        RuleFor(r => r.ArmorClass).InclusiveBetween(0, 50);
        RuleFor(r => r.Initiative).InclusiveBetween(-10, 20);
        RuleFor(r => r.Speed).InclusiveBetween(0, 300);
        RuleFor(r => r.HitDice).MaximumLength(Character.HitDiceMaxLength);
        RuleFor(r => r.HitDiceUsed).InclusiveBetween(0, Character.MaxLevel).When(r => r.HitDiceUsed.HasValue);
    }
}

public sealed class DeathSavesDtoValidator : AbstractValidator<DeathSavesDto>
{
    public DeathSavesDtoValidator()
    {
        RuleFor(x => x.Successes).InclusiveBetween(0, DeathSaves.RequiredCount);
        RuleFor(x => x.Failures).InclusiveBetween(0, DeathSaves.RequiredCount);
    }
}

public sealed class UpdateHitPointsRequestValidator : AbstractValidator<UpdateHitPointsRequest>
{
    public UpdateHitPointsRequestValidator()
    {
        RuleFor(r => r.CurrentHitPoints).GreaterThanOrEqualTo(0);
        RuleFor(r => r.TemporaryHitPoints).GreaterThanOrEqualTo(0);
        RuleFor(r => r.DeathSaves)
            .SetValidator(new DeathSavesDtoValidator()!)
            .When(r => r.DeathSaves is not null);
    }
}
