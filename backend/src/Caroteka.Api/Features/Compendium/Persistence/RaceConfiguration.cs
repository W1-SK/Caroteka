using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class RaceConfiguration : CompendiumEntryConfiguration<Race>
{
    protected override string TableName => "races";

    protected override void ConfigureTable(TableBuilder<Race> table) => HasTokenCheck(table, "size_token");

    protected override void ConfigureEntry(EntityTypeBuilder<Race> builder)
    {
        builder.Property(r => r.Size).HasMaxLength(50);
        builder.Property(r => r.SizeToken).HasMaxLength(CompendiumTokens.MaxLength);

        builder.HasIndex(r => new { r.Language, r.SizeToken });
    }
}
