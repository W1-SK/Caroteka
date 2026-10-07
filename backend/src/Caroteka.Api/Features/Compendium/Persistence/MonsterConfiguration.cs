using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class MonsterConfiguration : CompendiumEntryConfiguration<Monster>
{
    protected override string TableName => "monsters";

    protected override void ConfigureTable(TableBuilder<Monster> table)
    {
        // NULL (no fixed rating) passes the CHECK, matching the domain.
        table.HasCheckConstraint(
            "ck_monsters_challenge_rating",
            $"challenge_rating BETWEEN 0 AND {Monster.MaxChallengeRating.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        HasTokenCheck(table, "size_token");
        HasTokenCheck(table, "type_token");
        HasTokenCheck(table, "alignment_token");
    }

    protected override void ConfigureEntry(EntityTypeBuilder<Monster> builder)
    {
        builder.Property(m => m.Size).HasMaxLength(50);
        builder.Property(m => m.SizeToken).HasMaxLength(CompendiumTokens.MaxLength);
        builder.Property(m => m.Type).HasMaxLength(100);
        builder.Property(m => m.TypeToken).HasMaxLength(CompendiumTokens.MaxLength);
        builder.Property(m => m.Alignment).HasMaxLength(100);
        builder.Property(m => m.AlignmentToken).HasMaxLength(CompendiumTokens.MaxLength);
        // Fractional ratings (1/8, 1/4, 1/2) must stay exact for range filters.
        builder.Property(m => m.ChallengeRating).HasPrecision(6, 3);
        builder.Property(m => m.ChallengeRatingDisplay).HasMaxLength(20);

        builder.HasIndex(m => new { m.Language, m.ChallengeRating });
        builder.HasIndex(m => new { m.Language, m.TypeToken });
        builder.HasIndex(m => new { m.Language, m.SizeToken });
    }
}
