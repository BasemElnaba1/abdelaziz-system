using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddMultipleSupplierContractServices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SupplierContractService",
                columns: table => new
                {
                    SupplierContractId = table.Column<int>(type: "INTEGER", nullable: false),
                    TypeOfServiceId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierContractService", x => new { x.SupplierContractId, x.TypeOfServiceId });
                    table.ForeignKey(
                        name: "FK_SupplierContractService_SupplierContracts_SupplierContractId",
                        column: x => x.SupplierContractId,
                        principalTable: "SupplierContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierContractService_TypeOfServices_TypeOfServiceId",
                        column: x => x.TypeOfServiceId,
                        principalTable: "TypeOfServices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql(@"
                INSERT INTO SupplierContractService (SupplierContractId, TypeOfServiceId)
                SELECT Id, TypeOfServiceId FROM SupplierContracts WHERE TypeOfServiceId IS NOT NULL;");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierContractService_TypeOfServiceId",
                table: "SupplierContractService",
                column: "TypeOfServiceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SupplierContractService");
        }
    }
}
