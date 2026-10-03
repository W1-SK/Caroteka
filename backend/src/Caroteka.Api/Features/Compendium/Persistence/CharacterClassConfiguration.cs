using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class CharacterClassConfiguration : CompendiumEntryConfiguration<CharacterClass>
{
    protected override string TableName => "classes";

    protected override void ConfigureEntry(EntityTypeBuilder<CharacterClass> builder)
    {
        builder.Property(c => c.HitDie).HasMaxLength(10);
        builder.Property(c => c.PrimaryAbility).HasMaxLength(100);
        builder.Property(c => c.SpellcastingAbility).HasMaxLength(50);

        builder.HasIndex(c => new { c.Language, c.HitDie });

        builder.HasIndex(c => c.SavingThrows).HasMethod("gin");
    }
}
