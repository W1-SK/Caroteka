using Caroteka.Domain.Compendium;
using Caroteka.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Compendium.Persistence;

// Every collection gets its own table with the shared columns repeated; no EF inheritance mapping,
// so each table stays independently indexable and queries never join or filter on a discriminator.
internal abstract class CompendiumEntryConfiguration<TEntry> : IEntityTypeConfiguration<TEntry>
    where TEntry : CompendiumEntry
{
    private const string TokenPattern = "^[a-z0-9]+([ ''-][a-z0-9]+)*$";

    protected abstract string TableName { get; }

    public void Configure(EntityTypeBuilder<TEntry> builder)
    {
        builder.ToTable(TableName, table =>
        {
            // Mirrors the domain invariants so that raw SQL, the importer or a manual fix cannot bypass them.
            table.HasCheckConstraint($"ck_{TableName}_language", "language IN ('cs', 'en')");
            table.HasCheckConstraint($"ck_{TableName}_content_origin", "content_origin IN ('Srd', 'Full', 'Homebrew')");
            table.HasCheckConstraint($"ck_{TableName}_srd_origin", "is_srd = (content_origin = 'Srd')");
            table.HasCheckConstraint($"ck_{TableName}_homebrew_owner", "(content_origin = 'Homebrew') = (owner_user_id IS NOT NULL)");
            table.HasCheckConstraint(
                $"ck_{TableName}_homebrew_key",
                "(owner_user_id IS NULL AND key NOT LIKE '%|hb:%') OR (owner_user_id IS NOT NULL AND key LIKE ('%|hb:' || owner_user_id::text))");
            table.HasCheckConstraint($"ck_{TableName}_page", "page > 0");
            ConfigureTable(table);
        });

        builder.HasKey(e => e.Id);

        // Explicit order keeps the shared columns first in every table; collection columns follow.
        builder.Property(e => e.Id).HasColumnOrder(0).ValueGeneratedNever();
        builder.Property(e => e.Key).HasColumnOrder(1).HasMaxLength(CompendiumKey.MaxLength);
        builder.Property(e => e.Language).HasColumnOrder(2).HasMaxLength(2);
        builder.Property(e => e.Name).HasColumnOrder(3).HasMaxLength(CompendiumEntry.NameMaxLength);
        builder.Property(e => e.OriginalName).HasColumnOrder(4).HasMaxLength(CompendiumEntry.NameMaxLength);
        builder.Property(e => e.Source).HasColumnOrder(5).HasMaxLength(CompendiumEntry.SourceMaxLength);
        builder.Property(e => e.Page).HasColumnOrder(6);
        builder.Property(e => e.IsSrd).HasColumnOrder(7);
        builder.Property(e => e.ContentOrigin).HasColumnOrder(8).HasConversion<string>().HasMaxLength(20);

        builder.Property(e => e.OwnerUserId).HasColumnOrder(9);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(e => e.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // PostgreSQL re-serializes jsonb (key order, whitespace), so a re-import compares documents, not text;
        // otherwise every unchanged record would be reported and written as updated.
        builder.Property(e => e.DataJson).HasColumnOrder(10).HasColumnType("jsonb")
            .Metadata.SetValueComparer(JsonTextComparer.Instance);

        builder.HasIndex(e => new { e.Key, e.Language }).IsUnique();

        // Default listing: one language, optionally SRD-only, ordered by name.
        builder.HasIndex(e => new { e.Language, e.IsSrd, e.Name });

        builder.HasIndex(e => e.OwnerUserId).HasFilter("owner_user_id IS NOT NULL");

        ConfigureEntry(builder);
    }

    // Mirrors CompendiumTokens so a raw insert cannot store a display value where a filter token belongs.
    protected void HasTokenCheck(TableBuilder<TEntry> table, string column) =>
        table.HasCheckConstraint($"ck_{TableName}_{column}", $"{column} ~ '{TokenPattern}'");

    protected virtual void ConfigureEntry(EntityTypeBuilder<TEntry> builder)
    {
    }

    protected virtual void ConfigureTable(TableBuilder<TEntry> table)
    {
    }
}
