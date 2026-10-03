using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class ItemConfiguration : CompendiumEntryConfiguration<Item>
{
    protected override string TableName => "items";

    protected override void ConfigureEntry(EntityTypeBuilder<Item> builder)
    {
        builder.Property(i => i.ItemType).HasMaxLength(100);
        builder.Property(i => i.Rarity).HasMaxLength(50);
        builder.Property(i => i.Weight).HasPrecision(10, 3);

        builder.HasIndex(i => new { i.Language, i.Rarity });
        builder.HasIndex(i => new { i.Language, i.ItemType });

        builder.HasIndex(i => i.Properties).HasMethod("gin");
    }
}
