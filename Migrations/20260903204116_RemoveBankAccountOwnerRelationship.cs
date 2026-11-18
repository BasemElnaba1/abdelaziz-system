using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class RemoveBankAccountOwnerRelationship : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BankAccount_Owner_OwnerId",
                table: "BankAccount");

            migrationBuilder.DropIndex(
                name: "IX_BankAccount_OwnerId",
                table: "BankAccount");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "BankAccount");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "OwnerId",
                table: "BankAccount",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_BankAccount_OwnerId",
                table: "BankAccount",
                column: "OwnerId");

            migrationBuilder.AddForeignKey(
                name: "FK_BankAccount_Owner_OwnerId",
                table: "BankAccount",
                column: "OwnerId",
                principalTable: "Owner",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
