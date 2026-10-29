using Caroteka.Domain.Campaigns;
using Caroteka.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Campaigns.Persistence;

internal sealed class CampaignConfiguration : IEntityTypeConfiguration<Campaign>
{
    public void Configure(EntityTypeBuilder<Campaign> builder)
    {
        builder.ToTable("campaigns", table =>
        {
            table.HasCheckConstraint("ck_campaigns_encumbrance_rule", "encumbrance_rule IN ('None', 'Standard', 'Variant')");
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Name).HasMaxLength(Campaign.NameMaxLength);
        builder.Property(c => c.Description).HasMaxLength(Campaign.DescriptionMaxLength);
        builder.Property(c => c.Setting).HasMaxLength(Campaign.SettingMaxLength);
        builder.Property(c => c.InviteCode).HasMaxLength(Campaign.InviteCodeMaxLength);
        builder.Property(c => c.EncumbranceRule).HasConversion<string>().HasMaxLength(20);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(c => c.DungeonMasterUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.InviteCode).IsUnique();
        builder.HasIndex(c => c.DungeonMasterUserId);

        builder.Navigation(c => c.Members).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(c => c.Members)
            .WithOne()
            .HasForeignKey(m => m.CampaignId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(c => c.DmNotes).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(c => c.DmNotes)
            .WithOne()
            .HasForeignKey(n => n.CampaignId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
