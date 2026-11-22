using Caroteka.Domain.Characters;
using Caroteka.Domain.Identity;
using Caroteka.Domain.Spellbooks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Spellbooks.Persistence;

internal sealed class SpellbookConfiguration : IEntityTypeConfiguration<Spellbook>
{
    public void Configure(EntityTypeBuilder<Spellbook> builder)
    {
        builder.ToTable("spellbooks", table =>
        {
            table.HasCheckConstraint("ck_spellbooks_title", "btrim(title) <> ''");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Title).HasMaxLength(Spellbook.TitleMaxLength);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(s => s.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Character>()
            .WithMany()
            .HasForeignKey(s => s.CharacterId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(s => s.OwnerUserId);
        builder.HasIndex(s => s.CharacterId).HasFilter("character_id IS NOT NULL");

        builder.Navigation(s => s.Spells).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(s => s.Spells)
            .WithOne()
            .HasForeignKey(entry => entry.SpellbookId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
