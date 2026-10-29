using Caroteka.Domain.Campaigns;
using Caroteka.Domain.Characters;
using Caroteka.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Campaigns.Persistence;

internal sealed class DmNoteConfiguration : IEntityTypeConfiguration<DmNote>
{
    public void Configure(EntityTypeBuilder<DmNote> builder)
    {
        builder.ToTable("dm_notes", table =>
        {
            table.HasCheckConstraint("ck_dm_notes_visibility", "visibility IN ('DmOnly', 'SharedWithPlayer', 'Public')");
            table.HasCheckConstraint("ck_dm_notes_shared_user", "visibility <> 'SharedWithPlayer' OR related_user_id IS NOT NULL");
        });

        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();

        builder.Property(n => n.Title).HasMaxLength(DmNote.TitleMaxLength);
        builder.Property(n => n.Content).HasMaxLength(DmNote.ContentMaxLength);
        builder.Property(n => n.Visibility).HasConversion<string>().HasMaxLength(20);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(n => n.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Character>()
            .WithMany()
            .HasForeignKey(n => n.RelatedCharacterId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(n => n.RelatedUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(n => new { n.CampaignId, n.CreatedAt });
    }
}
