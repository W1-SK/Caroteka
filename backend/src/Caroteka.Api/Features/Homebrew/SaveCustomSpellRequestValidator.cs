using Caroteka.Domain.Compendium;
using FluentValidation;

namespace Caroteka.Api.Features.Homebrew;

public sealed class SaveCustomSpellRequestValidator : AbstractValidator<SaveCustomSpellRequest>
{
    public SaveCustomSpellRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(Spell.CustomNameMaxLength);
        RuleFor(r => r.Level).InclusiveBetween(Spell.MinLevel, Spell.MaxLevel);
        RuleFor(r => r.School)
            .Must(school => SpellSchools.TryNormalize(school, out _))
            .WithMessage($"'School' must be one of: {string.Join(", ", SpellSchools.All)}.");

        RuleFor(r => r.CastingTime).NotEmpty().MaximumLength(Spell.CustomTextMaxLength);
        RuleFor(r => r.Range).NotEmpty().MaximumLength(Spell.CustomTextMaxLength);
        RuleFor(r => r.Components).NotEmpty().MaximumLength(Spell.CustomTextMaxLength);
        RuleFor(r => r.Duration).NotEmpty().MaximumLength(Spell.CustomTextMaxLength);
        RuleFor(r => r.Classes).MaximumLength(Spell.CustomTextMaxLength);
        RuleFor(r => r.DamageTypes).MaximumLength(Spell.CustomTextMaxLength);
        RuleFor(r => r.SavingThrow).MaximumLength(Spell.CustomTextMaxLength);
        RuleFor(r => r.Description).MaximumLength(Spell.CustomDescriptionMaxLength);
    }
}
