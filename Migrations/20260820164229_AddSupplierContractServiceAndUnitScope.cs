using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierContractServiceAndUnitScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TypeOfServiceId",
                table: "SupplierContracts",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UnitId",
                table: "SupplierContracts",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierContracts_TypeOfServiceId",
                table: "SupplierContracts",
                column: "TypeOfServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierContracts_UnitId",
                table: "SupplierContracts",
                column: "UnitId");

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierContracts_TypeOfServices_TypeOfServiceId",
                table: "SupplierContracts",
                column: "TypeOfServiceId",
                principalTable: "TypeOfServices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierContracts_Unit_UnitId",
                table: "SupplierContracts",
                column: "UnitId",
                principalTable: "Unit",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SupplierContracts_TypeOfServices_TypeOfServiceId",
                table: "SupplierContracts");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierContracts_Unit_UnitId",
                table: "SupplierContracts");

            migrationBuilder.DropIndex(
                name: "IX_SupplierContracts_TypeOfServiceId",
                table: "SupplierContracts");

            migrationBuilder.DropIndex(
                name: "IX_SupplierContracts_UnitId",
                table: "SupplierContracts");

            migrationBuilder.DropColumn(
                name: "TypeOfServiceId",
                table: "SupplierContracts");

            migrationBuilder.DropColumn(
                name: "UnitId",
                table: "SupplierContracts");
        }
    }
}
