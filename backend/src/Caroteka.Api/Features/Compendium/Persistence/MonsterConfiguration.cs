using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class MonsterConfiguration : CompendiumEntryConfiguration<Monster>
{
    protected override string TableName => "monsters";

    protected override void ConfigureTable(TableBuilder<Monster> table) =>
        table.HasCheckConstraint(
            "ck_monsters_challenge_rating",
            $"challenge_rating BETWEEN 0 AND {Monster.MaxChallengeRating.ToString(System.Globalization.CultureInfo.InvariantCulture)}");

    protected override void ConfigureEntry(EntityTypeBuilder<Monster> builder)
    {
        builder.Property(m => m.Size).HasMaxLength(50);
        builder.Property(m => m.Type).HasMaxLength(100);
        builder.Property(m => m.Alignment).HasMaxLength(100);
        // Fractional ratings (1/8, 1/4, 1/2) must stay exact for range filters.
        builder.Property(m => m.ChallengeRating).HasPrecision(6, 3);
        builder.Property(m => m.ChallengeRatingDisplay).HasMaxLength(20);

        builder.HasIndex(m => new { m.Language, m.ChallengeRating });
        builder.HasIndex(m => new { m.Language, m.Type });
    }
}
