using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierGoods : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SupplierGoods",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SupplierId = table.Column<int>(type: "INTEGER", nullable: false),
                    TypeOfServiceId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    EstimatedPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierGoods", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierGoods_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierGoods_TypeOfServices_TypeOfServiceId",
                        column: x => x.TypeOfServiceId,
                        principalTable: "TypeOfServices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RequestGoods",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RequestId = table.Column<int>(type: "INTEGER", nullable: false),
                    SupplierGoodId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    EstimatedPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Quantity = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequestGoods", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RequestGoods_Requests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "Requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RequestGoods_SupplierGoods_SupplierGoodId",
                        column: x => x.SupplierGoodId,
                        principalTable: "SupplierGoods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RequestGoods_RequestId_SupplierGoodId",
                table: "RequestGoods",
                columns: new[] { "RequestId", "SupplierGoodId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RequestGoods_SupplierGoodId",
                table: "RequestGoods",
                column: "SupplierGoodId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierGoods_SupplierId_TypeOfServiceId_IsActive",
                table: "SupplierGoods",
                columns: new[] { "SupplierId", "TypeOfServiceId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierGoods_TypeOfServiceId",
                table: "SupplierGoods",
                column: "TypeOfServiceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RequestGoods");

            migrationBuilder.DropTable(
                name: "SupplierGoods");
        }
    }
}
