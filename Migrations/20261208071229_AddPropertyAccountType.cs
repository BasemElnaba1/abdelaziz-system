using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddPropertyAccountType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AccountType",
                table: "PropertyBankAccount",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_PropertyBankAccount_ProjectId_AccountType_IsActive",
                table: "PropertyBankAccount",
                columns: new[] { "ProjectId", "AccountType", "IsActive" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PropertyBankAccount_AccountType",
                table: "PropertyBankAccount",
                sql: "AccountType IN (0, 1)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PropertyBankAccount_ProjectId_AccountType_IsActive",
                table: "PropertyBankAccount");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PropertyBankAccount_AccountType",
                table: "PropertyBankAccount");

            migrationBuilder.DropColumn(
                name: "AccountType",
                table: "PropertyBankAccount");
        }
    }
}
