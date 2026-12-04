using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Campaigns;
using Caroteka.Domain.Characters;
using Caroteka.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Campaigns.Persistence;

internal sealed class CampaignMemberConfiguration : IEntityTypeConfiguration<CampaignMember>
{
    public void Configure(EntityTypeBuilder<CampaignMember> builder)
    {
        builder.ToTable("campaign_members", table =>
        {
            table.HasCheckConstraint("ck_campaign_members_role", "member_role IN ('DungeonMaster', 'Player', 'Spectator')");
        });

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.MemberRole).HasConversion<string>().HasMaxLength(20);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Character>()
            .WithMany()
            .HasForeignKey(m => m.CharacterId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(m => new { m.CampaignId, m.UserId }).IsUnique();
        builder.HasIndex(m => m.UserId);
        // A character belongs to at most one campaign, so it can be the assigned character of only one member row.
        builder.HasIndex(m => m.CharacterId)
            .IsUnique()
            .HasFilter("character_id IS NOT NULL")
            .HasDatabaseName("ux_campaign_members_character_id");

        builder.HasXminRowVersion();
    }
}
