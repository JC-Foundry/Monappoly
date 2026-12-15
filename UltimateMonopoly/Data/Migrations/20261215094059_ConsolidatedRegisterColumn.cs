using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UltimateMonopoly.Data.Migrations
{
    /// <inheritdoc />
    public partial class ConsolidatedRegisterColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Carry the app's registration dates into JC.Identity's column before the old one goes.
            // Only fill nulls, so a value JC.Identity already wrote (admin seeder) is kept.
            migrationBuilder.Sql(
                "UPDATE `AspNetUsers` SET `RegistrationUtc` = `RegisteredUtc` WHERE `RegistrationUtc` IS NULL;");

            migrationBuilder.DropColumn(
                name: "RegisteredUtc",
                table: "AspNetUsers");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "RegisteredUtc",
                table: "AspNetUsers",
                type: "datetime(6)",
                nullable: true);

            // Restore the old column's values from JC.Identity's column (which stays — it belongs to Jcpv7Upgrade).
            migrationBuilder.Sql(
                "UPDATE `AspNetUsers` SET `RegisteredUtc` = `RegistrationUtc`;");
        }
    }
}
