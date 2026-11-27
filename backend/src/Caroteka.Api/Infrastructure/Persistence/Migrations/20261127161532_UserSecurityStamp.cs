using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caroteka.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UserSecurityStamp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Each existing account needs its own random stamp; a shared default would be a known value.
            migrationBuilder.AddColumn<Guid>(
                name: "security_stamp",
                table: "users",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql("UPDATE users SET security_stamp = gen_random_uuid();");

            migrationBuilder.AlterColumn<Guid>(
                name: "security_stamp",
                table: "users",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "security_stamp",
                table: "users");
        }
    }
}
