using Caroteka.Domain.Spellbooks;
using FluentValidation;

namespace Caroteka.Api.Features.Spellbooks;

public sealed class SaveSpellbookRequestValidator : AbstractValidator<SaveSpellbookRequest>
{
    public SaveSpellbookRequestValidator()
    {
        RuleFor(r => r.Title).NotEmpty().MaximumLength(Spellbook.TitleMaxLength);
        RuleFor(r => r.CharacterId).NotEqual(Guid.Empty);

        RuleFor(r => r.Spells)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(spells => spells.Count <= Spellbook.MaxSpells)
            .WithMessage($"A spellbook can contain at most {Spellbook.MaxSpells} spells.")
            .DependentRules(() =>
            {
                RuleForEach(r => r.Spells)
                    .NotNull()
                    .ChildRules(spell => spell.RuleFor(s => s.SpellId).NotEmpty());

                RuleFor(r => r.Spells).Custom((spells, context) =>
                {
                    var seen = new HashSet<Guid>();
                    for (var index = 0; index < spells.Count; index++)
                    {
                        if (spells[index] is { SpellId: var spellId } && spellId != Guid.Empty && !seen.Add(spellId))
                        {
                            context.AddFailure($"Spells[{index}].SpellId", "The spell is already in the spellbook.");
                        }
                    }
                });
            });
    }
}
