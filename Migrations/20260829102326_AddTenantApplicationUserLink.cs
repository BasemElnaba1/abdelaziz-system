using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantApplicationUserLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApplicationUserId",
                table: "Tenant",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tenant_ApplicationUserId",
                table: "Tenant",
                column: "ApplicationUserId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Tenant_AspNetUsers_ApplicationUserId",
                table: "Tenant",
                column: "ApplicationUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tenant_AspNetUsers_ApplicationUserId",
                table: "Tenant");

            migrationBuilder.DropIndex(
                name: "IX_Tenant_ApplicationUserId",
                table: "Tenant");

            migrationBuilder.DropColumn(
                name: "ApplicationUserId",
                table: "Tenant");
        }
    }
}
