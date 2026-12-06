using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddReturnedChequeSettlementWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BankAccountTransaction_DirectionByType",
                table: "BankAccountTransaction");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BankAccountTransaction_Source",
                table: "BankAccountTransaction");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BankAccountTransaction_Type",
                table: "BankAccountTransaction");

            migrationBuilder.AddColumn<decimal>(
                name: "BounceFee",
                table: "Cheque",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "DepositAttemptCount",
                table: "Cheque",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql(
                "UPDATE Cheque SET DepositAttemptCount = 1 WHERE DateInsideAccount IS NOT NULL AND DepositAttemptCount = 0;");

            migrationBuilder.AddColumn<int>(
                name: "OriginalChequeId",
                table: "Cheque",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReturnNotes",
                table: "Cheque",
                type: "TEXT",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "ChequeSettlementId",
                table: "BankAccountTransaction",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ChequeSettlement",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Version = table.Column<Guid>(type: "TEXT", nullable: false),
                    ChequeId = table.Column<int>(type: "INTEGER", nullable: false),
                    PaymentId = table.Column<int>(type: "INTEGER", nullable: true),
                    Method = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    PaymentDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ClearedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    TargetBankAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    TransferReference = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ReceiptNumber = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ProofAttachment = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    ReplacementChequeId = table.Column<int>(type: "INTEGER", nullable: true),
                    DepositAttemptNumber = table.Column<int>(type: "INTEGER", nullable: true),
                    RequiresBankAccountTransaction = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreateDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUser = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUser = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChequeSettlement", x => x.Id);
                    table.CheckConstraint("CK_ChequeSettlement_Amount", "Amount > 0");
                    table.CheckConstraint("CK_ChequeSettlement_Method", "Method IN (1, 2, 3, 4)");
                    table.CheckConstraint("CK_ChequeSettlement_Status", "Status IN (0, 1, 2)");
                    table.ForeignKey(
                        name: "FK_ChequeSettlement_AspNetUsers_CreatedByUser",
                        column: x => x.CreatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChequeSettlement_AspNetUsers_UpdatedByUser",
                        column: x => x.UpdatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChequeSettlement_BankAccount_TargetBankAccountId",
                        column: x => x.TargetBankAccountId,
                        principalTable: "BankAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChequeSettlement_Cheque_ChequeId",
                        column: x => x.ChequeId,
                        principalTable: "Cheque",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChequeSettlement_Cheque_ReplacementChequeId",
                        column: x => x.ReplacementChequeId,
                        principalTable: "Cheque",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChequeSettlement_Payment_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Cheque_OriginalChequeId",
                table: "Cheque",
                column: "OriginalChequeId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cheque_BounceFee",
                table: "Cheque",
                sql: "BounceFee >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cheque_DepositAttemptCount",
                table: "Cheque",
                sql: "DepositAttemptCount >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque",
                sql: "(Status = 0 AND ReturnedDate IS NULL) OR (Status = 1 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND (ReturnedDate IS NULL OR (DepositAttemptCount >= 2 AND ReturnReason <> ''))) OR (Status = 2 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NOT NULL AND (ReturnedDate IS NULL OR (ReturnedDate <= DateOfCollect AND ReturnReason <> ''))) OR (Status = 3 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '') OR (Status = 4 AND DateInsideAccount IS NOT NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '')");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_ChequeSettlementId",
                table: "BankAccountTransaction",
                column: "ChequeSettlementId",
                unique: true,
                filter: "ChequeSettlementId IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BankAccountTransaction_DirectionByType",
                table: "BankAccountTransaction",
                sql: "(TransactionType IN (1, 10, 11, 12, 13, 14, 15, 16, 21, 42) AND Direction = 1) OR (TransactionType IN (20, 30, 40, 41) AND Direction = 2)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BankAccountTransaction_Source",
                table: "BankAccountTransaction",
                sql: "(TransactionType = 1 AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 10 AND PaymentId IS NOT NULL AND CashId IS NOT NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 11 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NOT NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 12 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NOT NULL AND ChequeSettlementJournalId IS NOT NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 13 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NOT NULL AND ChequeSettlementJournalId IS NOT NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NOT NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType IN (14, 15, 16) AND ChequeSettlementId IS NOT NULL AND ChequeId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType IN (20, 21) AND ExpenseId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 30 AND SalaryId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND InstallmentId IS NULL) OR (TransactionType IN (40, 41, 42) AND InstallmentId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BankAccountTransaction_Type",
                table: "BankAccountTransaction",
                sql: "TransactionType IN (1, 10, 11, 12, 13, 14, 15, 16, 20, 21, 30, 40, 41, 42)");

            migrationBuilder.CreateIndex(
                name: "IX_ChequeSettlement_ChequeId_PaymentDate",
                table: "ChequeSettlement",
                columns: new[] { "ChequeId", "PaymentDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ChequeSettlement_CreatedByUser",
                table: "ChequeSettlement",
                column: "CreatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_ChequeSettlement_PaymentId",
                table: "ChequeSettlement",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_ChequeSettlement_ReplacementChequeId",
                table: "ChequeSettlement",
                column: "ReplacementChequeId",
                unique: true,
                filter: "ReplacementChequeId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ChequeSettlement_TargetBankAccountId",
                table: "ChequeSettlement",
                column: "TargetBankAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_ChequeSettlement_UpdatedByUser",
                table: "ChequeSettlement",
                column: "UpdatedByUser");

            migrationBuilder.AddForeignKey(
                name: "FK_BankAccountTransaction_ChequeSettlement_ChequeSettlementId",
                table: "BankAccountTransaction",
                column: "ChequeSettlementId",
                principalTable: "ChequeSettlement",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Cheque_Cheque_OriginalChequeId",
                table: "Cheque",
                column: "OriginalChequeId",
                principalTable: "Cheque",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BankAccountTransaction_ChequeSettlement_ChequeSettlementId",
                table: "BankAccountTransaction");

            migrationBuilder.DropForeignKey(
                name: "FK_Cheque_Cheque_OriginalChequeId",
                table: "Cheque");

            migrationBuilder.DropTable(
                name: "ChequeSettlement");

            migrationBuilder.DropIndex(
                name: "IX_Cheque_OriginalChequeId",
                table: "Cheque");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cheque_BounceFee",
                table: "Cheque");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cheque_DepositAttemptCount",
                table: "Cheque");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque");

            migrationBuilder.DropIndex(
                name: "IX_BankAccountTransaction_ChequeSettlementId",
                table: "BankAccountTransaction");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BankAccountTransaction_DirectionByType",
                table: "BankAccountTransaction");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BankAccountTransaction_Source",
                table: "BankAccountTransaction");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BankAccountTransaction_Type",
                table: "BankAccountTransaction");

            migrationBuilder.DropColumn(
                name: "BounceFee",
                table: "Cheque");

            migrationBuilder.DropColumn(
                name: "DepositAttemptCount",
                table: "Cheque");

            migrationBuilder.DropColumn(
                name: "OriginalChequeId",
                table: "Cheque");

            migrationBuilder.DropColumn(
                name: "ReturnNotes",
                table: "Cheque");

            migrationBuilder.DropColumn(
                name: "ChequeSettlementId",
                table: "BankAccountTransaction");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque",
                sql: "(Status = 0 AND ReturnedDate IS NULL) OR (Status = 1 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NULL) OR (Status = 2 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NOT NULL AND (ReturnedDate IS NULL OR (ReturnedDate <= DateOfCollect AND ReturnReason <> ''))) OR (Status = 3 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BankAccountTransaction_DirectionByType",
                table: "BankAccountTransaction",
                sql: "(TransactionType IN (1, 10, 11, 12, 13, 21, 42) AND Direction = 1) OR (TransactionType IN (20, 30, 40, 41) AND Direction = 2)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BankAccountTransaction_Source",
                table: "BankAccountTransaction",
                sql: "(TransactionType = 1 AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 10 AND PaymentId IS NOT NULL AND CashId IS NOT NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 11 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NOT NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 12 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NOT NULL AND ChequeSettlementJournalId IS NOT NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 13 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NOT NULL AND ChequeSettlementJournalId IS NOT NULL AND FinancialReconciliationExecutionId IS NOT NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType IN (20, 21) AND ExpenseId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 30 AND SalaryId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND InstallmentId IS NULL) OR (TransactionType IN (40, 41, 42) AND InstallmentId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BankAccountTransaction_Type",
                table: "BankAccountTransaction",
                sql: "TransactionType IN (1, 10, 11, 12, 13, 20, 21, 30, 40, 41, 42)");
        }
    }
}
