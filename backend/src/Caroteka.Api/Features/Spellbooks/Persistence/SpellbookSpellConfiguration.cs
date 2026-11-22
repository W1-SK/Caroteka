using Caroteka.Domain.Compendium;
using Caroteka.Domain.Spellbooks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Spellbooks.Persistence;

internal sealed class SpellbookSpellConfiguration : IEntityTypeConfiguration<SpellbookSpell>
{
    public void Configure(EntityTypeBuilder<SpellbookSpell> builder)
    {
        builder.ToTable("spellbook_spells", table =>
        {
            table.HasCheckConstraint("ck_spellbook_spells_position", "position >= 0");
        });

        builder.HasKey(entry => new { entry.SpellbookId, entry.SpellId });

        // UNIQUE (spellbook_id, position) is created by hand in the migration: EF cannot model a deferrable
        // constraint, and a reorder briefly gives two entries the same position before the transaction commits.

        // Deleting a custom spell removes it from every spellbook in the same statement.
        builder.HasOne<Spell>()
            .WithMany()
            .HasForeignKey(entry => entry.SpellId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(entry => entry.SpellId);
    }
}
