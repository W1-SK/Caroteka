using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class AdventureConfiguration : CompendiumEntryConfiguration<Adventure>
{
    protected override string TableName => "adventures";

    protected override void ConfigureTable(TableBuilder<Adventure> table)
    {
        table.HasCheckConstraint(
            "ck_adventures_min_level",
            $"min_level BETWEEN {Adventure.MinCharacterLevel} AND {Adventure.MaxCharacterLevel}");
        table.HasCheckConstraint(
            "ck_adventures_max_level",
            $"max_level BETWEEN {Adventure.MinCharacterLevel} AND {Adventure.MaxCharacterLevel}");
        table.HasCheckConstraint("ck_adventures_level_order", "min_level <= max_level");
    }

    protected override void ConfigureEntry(EntityTypeBuilder<Adventure> builder)
    {
        builder.Property(a => a.Code).HasMaxLength(50);
        builder.Property(a => a.Storyline).HasMaxLength(200);
        builder.Property(a => a.Author).HasMaxLength(200);

        builder.HasIndex(a => new { a.Language, a.MinLevel, a.MaxLevel });
    }
}
