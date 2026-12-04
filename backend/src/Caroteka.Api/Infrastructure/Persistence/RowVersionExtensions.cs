using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Infrastructure.Persistence;

internal static class RowVersionExtensions
{
    public const string PropertyName = "RowVersion";

    // PostgreSQL bumps the xmin system column on every row write, so it serves as an optimistic concurrency token
    // without an extra column. It stays a shadow property to keep the domain free of persistence concerns.
    public static void HasXminRowVersion<TEntity>(this EntityTypeBuilder<TEntity> builder)
        where TEntity : class =>
        builder.Property<uint>(PropertyName)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .IsRowVersion();
}
