using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AllowPendingPaymentsWithoutMethodRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Payment_Method",
                table: "Payment");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payment_Method",
                table: "Payment",
                sql: "(TypeOfPayment = 0 AND TransferId IS NULL AND CashId IS NULL AND (State = 1 OR ChqeueId IS NOT NULL)) OR (TypeOfPayment = 1 AND ChqeueId IS NULL AND CashId IS NULL AND (State = 1 OR TransferId IS NOT NULL)) OR (TypeOfPayment = 2 AND ChqeueId IS NULL AND TransferId IS NULL AND (State = 1 OR CashId IS NOT NULL))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Payment_Method",
                table: "Payment");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payment_Method",
                table: "Payment",
                sql: "(TypeOfPayment = 0 AND ChqeueId IS NOT NULL AND TransferId IS NULL AND CashId IS NULL) OR (TypeOfPayment = 1 AND ChqeueId IS NULL AND TransferId IS NOT NULL AND CashId IS NULL) OR (TypeOfPayment = 2 AND ChqeueId IS NULL AND TransferId IS NULL AND CashId IS NOT NULL)");
        }
    }
}
