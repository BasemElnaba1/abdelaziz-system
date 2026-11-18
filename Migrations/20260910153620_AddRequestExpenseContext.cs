using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddRequestExpenseContext : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AssignedSupplierContractId",
                table: "Requests",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TenantId",
                table: "Requests",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "Expenses",
                type: "TEXT",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Requests_AssignedSupplierContractId",
                table: "Requests",
                column: "AssignedSupplierContractId");

            migrationBuilder.CreateIndex(
                name: "IX_Requests_TenantId",
                table: "Requests",
                column: "TenantId");

            migrationBuilder.AddForeignKey(
                name: "FK_Requests_SupplierContracts_AssignedSupplierContractId",
                table: "Requests",
                column: "AssignedSupplierContractId",
                principalTable: "SupplierContracts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Requests_Tenant_TenantId",
                table: "Requests",
                column: "TenantId",
                principalTable: "Tenant",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
            // Resolve only documented historical tenancies, never the unit's current occupant.
            migrationBuilder.Sql(@"UPDATE Requests SET TenantId = (
                SELECT t.Id FROM Tenant t
                WHERE t.ApplicationUserId = Requests.CreatedByUser
                  AND EXISTS (SELECT 1 FROM Contract c WHERE c.TenantId = t.Id
                    AND date(c.StartDate) <= date(Requests.Date) AND date(c.EndDate) >= date(Requests.Date)
                    AND (c.UnitId = Requests.UnitId OR EXISTS
                        (SELECT 1 FROM MultiUnit m WHERE m.ContractId = c.Id AND m.UnitId = Requests.UnitId)))
                LIMIT 1)
                WHERE TenantId IS NULL AND UnitId IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Requests_SupplierContracts_AssignedSupplierContractId",
                table: "Requests");

            migrationBuilder.DropForeignKey(
                name: "FK_Requests_Tenant_TenantId",
                table: "Requests");

            migrationBuilder.DropIndex(
                name: "IX_Requests_AssignedSupplierContractId",
                table: "Requests");

            migrationBuilder.DropIndex(
                name: "IX_Requests_TenantId",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "AssignedSupplierContractId",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "Expenses");
        }
    }
}
