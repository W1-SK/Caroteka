using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class RaceConfiguration : CompendiumEntryConfiguration<Race>
{
    protected override string TableName => "races";

    protected override void ConfigureEntry(EntityTypeBuilder<Race> builder)
    {
        builder.Property(r => r.Size).HasMaxLength(50);

        builder.HasIndex(r => new { r.Language, r.Size });
    }
}
