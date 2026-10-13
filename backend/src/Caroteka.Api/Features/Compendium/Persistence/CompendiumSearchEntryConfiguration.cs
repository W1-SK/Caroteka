using Caroteka.Api.Features.Compendium.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class CompendiumSearchEntryConfiguration : IEntityTypeConfiguration<CompendiumSearchEntry>
{
    public const string ViewName = "compendium_search_index";

    public void Configure(EntityTypeBuilder<CompendiumSearchEntry> builder)
    {
        builder.HasNoKey().ToView(ViewName);
    }
}
