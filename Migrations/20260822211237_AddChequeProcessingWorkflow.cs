using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddChequeProcessingWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BankAccountsId",
                table: "Cheque",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReturnReason",
                table: "Cheque",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ReturnedDate",
                table: "Cheque",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "Cheque",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // Preserve the meaning of the legacy operational dates. Existing rows
            // with a bank-deposit date were already sent; rows that also have a
            // collection date were already cleared.
            migrationBuilder.Sql(
                "UPDATE Cheque SET Status = CASE " +
                "WHEN DateInsideAccount IS NOT NULL AND DateOfCollect IS NOT NULL THEN 2 " +
                "WHEN DateInsideAccount IS NOT NULL THEN 1 " +
                "ELSE 0 END;");

            migrationBuilder.CreateIndex(
                name: "IX_Cheque_BankAccountsId",
                table: "Cheque",
                column: "BankAccountsId");

            migrationBuilder.CreateIndex(
                name: "IX_Cheque_Status_ReceivedDate",
                table: "Cheque",
                columns: new[] { "Status", "ReceivedDate" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque",
                sql: "(Status = 0 AND ReturnedDate IS NULL) OR (Status = 1 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NULL) OR (Status = 2 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NOT NULL AND ReturnedDate IS NULL) OR (Status = 3 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '')");

            migrationBuilder.AddForeignKey(
                name: "FK_Cheque_BankAccount_BankAccountsId",
                table: "Cheque",
                column: "BankAccountsId",
                principalTable: "BankAccount",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Cheque_BankAccount_BankAccountsId",
                table: "Cheque");

            migrationBuilder.DropIndex(
                name: "IX_Cheque_BankAccountsId",
                table: "Cheque");

            migrationBuilder.DropIndex(
                name: "IX_Cheque_Status_ReceivedDate",
                table: "Cheque");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque");

            migrationBuilder.DropColumn(
                name: "BankAccountsId",
                table: "Cheque");

            migrationBuilder.DropColumn(
                name: "ReturnReason",
                table: "Cheque");

            migrationBuilder.DropColumn(
                name: "ReturnedDate",
                table: "Cheque");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Cheque");
        }
    }
}
