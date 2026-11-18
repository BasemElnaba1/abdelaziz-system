using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddUniquePaymentMethodOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payment_CashId",
                table: "Payment");

            migrationBuilder.DropIndex(
                name: "IX_Payment_ChqeueId",
                table: "Payment");

            migrationBuilder.DropIndex(
                name: "IX_Payment_TransferId",
                table: "Payment");

            migrationBuilder.CreateIndex(
                name: "IX_Payment_CashId",
                table: "Payment",
                column: "CashId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payment_ChqeueId",
                table: "Payment",
                column: "ChqeueId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payment_TransferId",
                table: "Payment",
                column: "TransferId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payment_CashId",
                table: "Payment");

            migrationBuilder.DropIndex(
                name: "IX_Payment_ChqeueId",
                table: "Payment");

            migrationBuilder.DropIndex(
                name: "IX_Payment_TransferId",
                table: "Payment");

            migrationBuilder.CreateIndex(
                name: "IX_Payment_CashId",
                table: "Payment",
                column: "CashId");

            migrationBuilder.CreateIndex(
                name: "IX_Payment_ChqeueId",
                table: "Payment",
                column: "ChqeueId");

            migrationBuilder.CreateIndex(
                name: "IX_Payment_TransferId",
                table: "Payment",
                column: "TransferId");
        }
    }
}
