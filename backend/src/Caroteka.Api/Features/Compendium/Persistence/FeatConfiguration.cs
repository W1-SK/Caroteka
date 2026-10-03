using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class FeatConfiguration : CompendiumEntryConfiguration<Feat>
{
    protected override string TableName => "feats";

    protected override void ConfigureEntry(EntityTypeBuilder<Feat> builder)
    {
        builder.Property(f => f.Category).HasMaxLength(50);

        builder.HasIndex(f => new { f.Language, f.Category });
    }
}
