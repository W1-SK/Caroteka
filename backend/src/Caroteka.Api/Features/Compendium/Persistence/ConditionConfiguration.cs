using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class ConditionConfiguration : CompendiumEntryConfiguration<Condition>
{
    protected override string TableName => "conditions";

    protected override void ConfigureTable(TableBuilder<Condition> table) => HasTokenCheck(table, "condition_type_token");

    protected override void ConfigureEntry(EntityTypeBuilder<Condition> builder)
    {
        builder.Property(c => c.ConditionType).HasMaxLength(50);
        builder.Property(c => c.ConditionTypeToken).HasMaxLength(CompendiumTokens.MaxLength);

        builder.HasIndex(c => new { c.Language, c.ConditionTypeToken });
    }
}
