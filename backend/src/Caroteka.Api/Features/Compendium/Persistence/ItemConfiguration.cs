using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class ItemConfiguration : CompendiumEntryConfiguration<Item>
{
    protected override string TableName => "items";

    protected override void ConfigureTable(TableBuilder<Item> table)
    {
        table.HasCheckConstraint("ck_items_weight", "weight >= 0");
        table.HasCheckConstraint("ck_items_value_in_copper", "value_in_copper >= 0");
        HasTokenCheck(table, "item_type_token");
        HasTokenCheck(table, "rarity_token");
    }

    protected override void ConfigureEntry(EntityTypeBuilder<Item> builder)
    {
        builder.Property(i => i.ItemType).HasMaxLength(100);
        builder.Property(i => i.ItemTypeToken).HasMaxLength(CompendiumTokens.MaxLength);
        builder.Property(i => i.Rarity).HasMaxLength(50);
        builder.Property(i => i.RarityToken).HasMaxLength(CompendiumTokens.MaxLength);
        // Ounce-based weights such as 0.0625 lb need four decimals to survive a round trip.
        builder.Property(i => i.Weight).HasPrecision(10, 4);

        builder.HasIndex(i => new { i.Language, i.RarityToken });
        builder.HasIndex(i => new { i.Language, i.ItemTypeToken });

        builder.HasIndex(i => i.Properties).HasMethod("gin");
    }
}
