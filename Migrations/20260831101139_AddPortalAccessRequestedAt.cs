using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddPortalAccessRequestedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PortalAccessRequestedAt",
                table: "AspNetUsers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE AspNetUsers SET PortalAccessRequestedAt = CURRENT_TIMESTAMP WHERE PortalAccessRequestedAt IS NULL;");

            migrationBuilder.AlterColumn<DateTime>(
                name: "PortalAccessRequestedAt",
                table: "AspNetUsers",
                type: "TEXT",
                nullable: false,
                defaultValue: DateTime.UnixEpoch,
                oldClrType: typeof(DateTime),
                oldType: "TEXT",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PortalAccessRequestedAt",
                table: "AspNetUsers");
        }
    }
}
