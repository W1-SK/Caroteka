using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class BookConfiguration : CompendiumEntryConfiguration<Book>
{
    protected override string TableName => "books";

    protected override void ConfigureEntry(EntityTypeBuilder<Book> builder)
    {
        builder.Property(b => b.Code).HasMaxLength(50);
        builder.Property(b => b.BookGroup).HasMaxLength(50);
        builder.Property(b => b.Author).HasMaxLength(200);

        builder.HasIndex(b => new { b.Language, b.BookGroup });
    }
}
