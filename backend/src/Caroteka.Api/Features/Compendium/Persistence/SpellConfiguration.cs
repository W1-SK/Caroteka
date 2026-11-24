using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class SpellConfiguration : CompendiumEntryConfiguration<Spell>
{
    protected override string TableName => "spells";

    protected override void ConfigureTable(TableBuilder<Spell> table)
    {
        table.HasCheckConstraint("ck_spells_level", $"level BETWEEN {Spell.MinLevel} AND {Spell.MaxLevel}");
        HasTokenCheck(table, "school_token");
        table.HasCheckConstraint("ck_spells_homebrew_updated_at", "owner_user_id IS NULL OR updated_at IS NOT NULL");
    }

    protected override void ConfigureEntry(EntityTypeBuilder<Spell> builder)
    {
        builder.Property(s => s.School).HasMaxLength(50);
        builder.Property(s => s.SchoolToken).HasMaxLength(CompendiumTokens.MaxLength);

        builder.HasIndex(s => new { s.Language, s.Level });
        builder.HasIndex(s => new { s.Language, s.SchoolToken });

        builder.HasIndex(s => s.Classes).HasMethod("gin");
        builder.HasIndex(s => s.DamageTypes).HasMethod("gin");
        builder.HasIndex(s => s.SavingThrows).HasMethod("gin");
    }
}
