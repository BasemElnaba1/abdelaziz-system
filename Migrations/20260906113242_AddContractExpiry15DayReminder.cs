using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddContractExpiry15DayReminder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantEmailLog_ContractId_Type",
                table: "TenantEmailLog");

            migrationBuilder.CreateIndex(
                name: "IX_TenantEmailLog_ContractId_Type",
                table: "TenantEmailLog",
                columns: new[] { "ContractId", "Type" },
                unique: true,
                filter: "Type IN ('ContractExpiry30Day', 'ContractExpiry15Day')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantEmailLog_ContractId_Type",
                table: "TenantEmailLog");

            migrationBuilder.CreateIndex(
                name: "IX_TenantEmailLog_ContractId_Type",
                table: "TenantEmailLog",
                columns: new[] { "ContractId", "Type" },
                unique: true,
                filter: "Type = 'ContractExpiry30Day'");
        }
    }
}
