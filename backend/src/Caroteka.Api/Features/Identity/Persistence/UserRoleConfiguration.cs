using Caroteka.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caroteka.Api.Features.Identity.Persistence;

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("user_roles", table =>
        {
            table.HasCheckConstraint("ck_user_roles_role", "role IN ('Player', 'DungeonMaster', 'Admin')");
        });

        builder.HasKey(r => new { r.UserId, r.Role });

        builder.Property(r => r.Role)
            .HasConversion<string>()
            .HasMaxLength(32);
    }
}
