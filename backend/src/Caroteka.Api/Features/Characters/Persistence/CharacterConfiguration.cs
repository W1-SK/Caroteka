using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Campaigns;
using Caroteka.Domain.Characters;
using Caroteka.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Characters.Persistence;

internal sealed class CharacterConfiguration : IEntityTypeConfiguration<Character>
{
    public void Configure(EntityTypeBuilder<Character> builder)
    {
        builder.ToTable("characters", table =>
        {
            table.HasCheckConstraint("ck_characters_level", $"level BETWEEN {Character.MinLevel} AND {Character.MaxLevel}");
            table.HasCheckConstraint("ck_characters_max_hp", "max_hit_points > 0");
            table.HasCheckConstraint("ck_characters_current_hp", "current_hit_points >= 0 AND current_hit_points <= max_hit_points");
            table.HasCheckConstraint("ck_characters_temp_hp", "temporary_hit_points >= 0");
            table.HasCheckConstraint("ck_characters_xp", "experience_points >= 0");
            table.HasCheckConstraint("ck_characters_ac", "armor_class >= 0");
            table.HasCheckConstraint("ck_characters_speed", "speed >= 0");
            table.HasCheckConstraint("ck_characters_hit_dice_used", "hit_dice_used BETWEEN 0 AND level");
            table.HasCheckConstraint(
                "ck_characters_ability_scores",
                $"strength BETWEEN {AbilityScores.MinScore} AND {AbilityScores.MaxScore} " +
                $"AND dexterity BETWEEN {AbilityScores.MinScore} AND {AbilityScores.MaxScore} " +
                $"AND constitution BETWEEN {AbilityScores.MinScore} AND {AbilityScores.MaxScore} " +
                $"AND intelligence BETWEEN {AbilityScores.MinScore} AND {AbilityScores.MaxScore} " +
                $"AND wisdom BETWEEN {AbilityScores.MinScore} AND {AbilityScores.MaxScore} " +
                $"AND charisma BETWEEN {AbilityScores.MinScore} AND {AbilityScores.MaxScore}");
            table.HasCheckConstraint(
                "ck_characters_death_saves",
                $"death_save_successes BETWEEN 0 AND {DeathSaves.RequiredCount} " +
                $"AND death_save_failures BETWEEN 0 AND {DeathSaves.RequiredCount}");
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasXminRowVersion();

        builder.Property(c => c.Name).HasMaxLength(Character.NameMaxLength);
        builder.Property(c => c.ClassName).HasMaxLength(Character.ClassNameMaxLength);
        builder.Property(c => c.Subclass).HasMaxLength(Character.SubclassMaxLength);
        builder.Property(c => c.RaceName).HasMaxLength(Character.RaceNameMaxLength);
        builder.Property(c => c.SubraceName).HasMaxLength(Character.SubraceNameMaxLength);
        builder.Property(c => c.Background).HasMaxLength(Character.BackgroundMaxLength);
        builder.Property(c => c.Alignment).HasMaxLength(Character.AlignmentMaxLength);
        builder.Property(c => c.HitDice).HasMaxLength(Character.HitDiceMaxLength);
        builder.Property(c => c.HitDiceUsed).HasDefaultValue(0);

        builder.OwnsOne(c => c.AbilityScores, scores =>
        {
            scores.Property(s => s.Strength).HasColumnName("strength");
            scores.Property(s => s.Dexterity).HasColumnName("dexterity");
            scores.Property(s => s.Constitution).HasColumnName("constitution");
            scores.Property(s => s.Intelligence).HasColumnName("intelligence");
            scores.Property(s => s.Wisdom).HasColumnName("wisdom");
            scores.Property(s => s.Charisma).HasColumnName("charisma");
        });

        builder.OwnsOne(c => c.DeathSaves, saves =>
        {
            saves.Property(d => d.Successes).HasColumnName("death_save_successes");
            saves.Property(d => d.Failures).HasColumnName("death_save_failures");
        });

        builder.Property(c => c.SheetData).HasJsonbConversion();
        builder.Property(c => c.Inventory).HasJsonbConversion();
        builder.Property(c => c.Spellbook).HasJsonbConversion();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(c => c.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Campaign>()
            .WithMany()
            .HasForeignKey(c => c.CampaignId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(c => c.OwnerUserId);
        builder.HasIndex(c => c.CampaignId).HasFilter("campaign_id IS NOT NULL");
    }
}
