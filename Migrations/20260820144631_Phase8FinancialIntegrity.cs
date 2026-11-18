using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class Phase8FinancialIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Expenses_RequestId",
                table: "Expenses");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_SupplierContractId",
                table: "Expenses");

            migrationBuilder.DropIndex(
                name: "IX_Contract_UnitId",
                table: "Contract");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payment_Amount",
                table: "Payment",
                sql: "Amount >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payment_Method",
                table: "Payment",
                sql: "(TypeOfPayment = 0 AND ChqeueId IS NOT NULL AND TransferId IS NULL AND CashId IS NULL) OR (TypeOfPayment = 1 AND ChqeueId IS NULL AND TransferId IS NOT NULL AND CashId IS NULL) OR (TypeOfPayment = 2 AND ChqeueId IS NULL AND TransferId IS NULL AND CashId IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payment_ObligationPeriod",
                table: "Payment",
                sql: "ObligationPeriodStart IS NULL AND ObligationPeriodEnd IS NULL OR ObligationPeriodStart IS NOT NULL AND ObligationPeriodEnd IS NOT NULL AND ObligationPeriodEnd >= ObligationPeriodStart");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_RequestId_Date",
                table: "Expenses",
                columns: new[] { "RequestId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_SupplierContractId_Date",
                table: "Expenses",
                columns: new[] { "SupplierContractId", "Date" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Expenses_Amount",
                table: "Expenses",
                sql: "Amount >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Expenses_Source",
                table: "Expenses",
                sql: "(RequestId IS NOT NULL AND SupplierContractId IS NULL) OR (RequestId IS NULL AND SupplierContractId IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Deposit_Method",
                table: "Deposit",
                sql: "(DepositType = 0 AND CashId IS NOT NULL AND ChequeId IS NULL AND ChequeWithOutDateId IS NULL) OR (DepositType = 1 AND CashId IS NULL AND ChequeId IS NOT NULL AND ChequeWithOutDateId IS NULL) OR (DepositType = 2 AND CashId IS NULL AND ChequeId IS NULL AND ChequeWithOutDateId IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Deposit_Reforms",
                table: "Deposit",
                sql: "Reforms >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_Contract_UnitId_StartDate_EndDate",
                table: "Contract",
                columns: new[] { "UnitId", "StartDate", "EndDate" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Contract_DateRange",
                table: "Contract",
                sql: "EndDate > StartDate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Payment_Amount",
                table: "Payment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payment_Method",
                table: "Payment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payment_ObligationPeriod",
                table: "Payment");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_RequestId_Date",
                table: "Expenses");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_SupplierContractId_Date",
                table: "Expenses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Expenses_Amount",
                table: "Expenses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Expenses_Source",
                table: "Expenses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Deposit_Method",
                table: "Deposit");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Deposit_Reforms",
                table: "Deposit");

            migrationBuilder.DropIndex(
                name: "IX_Contract_UnitId_StartDate_EndDate",
                table: "Contract");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Contract_DateRange",
                table: "Contract");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_RequestId",
                table: "Expenses",
                column: "RequestId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_SupplierContractId",
                table: "Expenses",
                column: "SupplierContractId");

            migrationBuilder.CreateIndex(
                name: "IX_Contract_UnitId",
                table: "Contract",
                column: "UnitId");
        }
    }
}
