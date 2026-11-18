using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddBankAccountTransactionLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "RequiresBankAccountTransaction",
                table: "Transfer",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresBankAccountTransaction",
                table: "Salaries",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresBankAccountTransaction",
                table: "Installment",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresBankAccountTransaction",
                table: "Expenses",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresBankAccountTransaction",
                table: "ChequeSettlementJournal",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresBankAccountTransaction",
                table: "Cash",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "BankAccountLedgerBaseline",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    BankAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                    OpeningBalance = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ActivatedDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreateDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUser = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUser = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankAccountLedgerBaseline", x => x.Id);
                    table.CheckConstraint("CK_BankAccountLedgerBaseline_Balance", "OpeningBalance >= 0");
                    table.ForeignKey(
                        name: "FK_BankAccountLedgerBaseline_AspNetUsers_CreatedByUser",
                        column: x => x.CreatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankAccountLedgerBaseline_AspNetUsers_UpdatedByUser",
                        column: x => x.UpdatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankAccountLedgerBaseline_BankAccount_BankAccountId",
                        column: x => x.BankAccountId,
                        principalTable: "BankAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BankAccountTransaction",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    BankAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                    TransactionType = table.Column<int>(type: "INTEGER", nullable: false),
                    Direction = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    BalanceBefore = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    BalanceAfter = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TransactionDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    PaymentId = table.Column<int>(type: "INTEGER", nullable: true),
                    CashId = table.Column<int>(type: "INTEGER", nullable: true),
                    TransferId = table.Column<int>(type: "INTEGER", nullable: true),
                    ChequeId = table.Column<int>(type: "INTEGER", nullable: true),
                    ChequeSettlementJournalId = table.Column<int>(type: "INTEGER", nullable: true),
                    FinancialReconciliationExecutionId = table.Column<int>(type: "INTEGER", nullable: true),
                    ExpenseId = table.Column<int>(type: "INTEGER", nullable: true),
                    SalaryId = table.Column<int>(type: "INTEGER", nullable: true),
                    InstallmentId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreateDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUser = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUser = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankAccountTransaction", x => x.Id);
                    table.CheckConstraint("CK_BankAccountTransaction_Amount", "Amount > 0");
                    table.CheckConstraint("CK_BankAccountTransaction_Arithmetic", "(Direction = 1 AND BalanceAfter = BalanceBefore + Amount) OR (Direction = 2 AND BalanceAfter = BalanceBefore - Amount)");
                    table.CheckConstraint("CK_BankAccountTransaction_Direction", "Direction IN (1, 2)");
                    table.CheckConstraint("CK_BankAccountTransaction_DirectionByType", "(TransactionType IN (1, 10, 11, 12, 13, 21, 42) AND Direction = 1) OR (TransactionType IN (20, 30, 40, 41) AND Direction = 2)");
                    table.CheckConstraint("CK_BankAccountTransaction_NotDeleted", "IsDeleted = 0");
                    table.CheckConstraint("CK_BankAccountTransaction_Source", "(TransactionType = 1 AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 10 AND PaymentId IS NOT NULL AND CashId IS NOT NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 11 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NOT NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 12 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NOT NULL AND ChequeSettlementJournalId IS NOT NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 13 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NOT NULL AND ChequeSettlementJournalId IS NOT NULL AND FinancialReconciliationExecutionId IS NOT NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType IN (20, 21) AND ExpenseId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType = 30 AND SalaryId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND InstallmentId IS NULL) OR (TransactionType IN (40, 41, 42) AND InstallmentId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL)");
                    table.CheckConstraint("CK_BankAccountTransaction_Type", "TransactionType IN (1, 10, 11, 12, 13, 20, 21, 30, 40, 41, 42)");
                    table.ForeignKey(
                        name: "FK_BankAccountTransaction_AspNetUsers_CreatedByUser",
                        column: x => x.CreatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankAccountTransaction_AspNetUsers_UpdatedByUser",
                        column: x => x.UpdatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankAccountTransaction_BankAccount_BankAccountId",
                        column: x => x.BankAccountId,
                        principalTable: "BankAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankAccountTransaction_Cash_CashId",
                        column: x => x.CashId,
                        principalTable: "Cash",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankAccountTransaction_ChequeSettlementJournal_ChequeSettlementJournalId",
                        column: x => x.ChequeSettlementJournalId,
                        principalTable: "ChequeSettlementJournal",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankAccountTransaction_Cheque_ChequeId",
                        column: x => x.ChequeId,
                        principalTable: "Cheque",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankAccountTransaction_Expenses_ExpenseId",
                        column: x => x.ExpenseId,
                        principalTable: "Expenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankAccountTransaction_FinancialReconciliationExecution_FinancialReconciliationExecutionId",
                        column: x => x.FinancialReconciliationExecutionId,
                        principalTable: "FinancialReconciliationExecution",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankAccountTransaction_Installment_InstallmentId",
                        column: x => x.InstallmentId,
                        principalTable: "Installment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankAccountTransaction_Payment_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankAccountTransaction_Salaries_SalaryId",
                        column: x => x.SalaryId,
                        principalTable: "Salaries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankAccountTransaction_Transfer_TransferId",
                        column: x => x.TransferId,
                        principalTable: "Transfer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountLedgerBaseline_BankAccountId",
                table: "BankAccountLedgerBaseline",
                column: "BankAccountId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountLedgerBaseline_CreatedByUser",
                table: "BankAccountLedgerBaseline",
                column: "CreatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountLedgerBaseline_UpdatedByUser",
                table: "BankAccountLedgerBaseline",
                column: "UpdatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_BankAccountId_Id",
                table: "BankAccountTransaction",
                columns: new[] { "BankAccountId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_BankAccountId_TransactionType",
                table: "BankAccountTransaction",
                columns: new[] { "BankAccountId", "TransactionType" },
                unique: true,
                filter: "TransactionType = 1");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_CashId",
                table: "BankAccountTransaction",
                column: "CashId",
                unique: true,
                filter: "CashId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_ChequeId",
                table: "BankAccountTransaction",
                column: "ChequeId");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_ChequeSettlementJournalId",
                table: "BankAccountTransaction",
                column: "ChequeSettlementJournalId",
                unique: true,
                filter: "ChequeSettlementJournalId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_CreatedByUser",
                table: "BankAccountTransaction",
                column: "CreatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_ExpenseId_TransactionType",
                table: "BankAccountTransaction",
                columns: new[] { "ExpenseId", "TransactionType" },
                unique: true,
                filter: "ExpenseId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_FinancialReconciliationExecutionId",
                table: "BankAccountTransaction",
                column: "FinancialReconciliationExecutionId",
                unique: true,
                filter: "FinancialReconciliationExecutionId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_InstallmentId_TransactionType",
                table: "BankAccountTransaction",
                columns: new[] { "InstallmentId", "TransactionType" },
                unique: true,
                filter: "InstallmentId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_PaymentId",
                table: "BankAccountTransaction",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_SalaryId_TransactionType",
                table: "BankAccountTransaction",
                columns: new[] { "SalaryId", "TransactionType" },
                unique: true,
                filter: "SalaryId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_TransactionDate",
                table: "BankAccountTransaction",
                column: "TransactionDate");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_TransferId",
                table: "BankAccountTransaction",
                column: "TransferId",
                unique: true,
                filter: "TransferId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_UpdatedByUser",
                table: "BankAccountTransaction",
                column: "UpdatedByUser");

            // Ledger adoption cutover: every Bank Account that existed before this
            // migration receives exactly one adoption baseline capturing its current
            // AccountValue. This is NOT a financial transaction and does NOT describe
            // how the historical balance was created; it only marks where ledger
            // tracking begins. BankAccount.AccountValue is intentionally not modified.
            migrationBuilder.Sql(
                """
                INSERT INTO BankAccountLedgerBaseline
                    (BankAccountId, OpeningBalance, ActivatedDate, CreateDate, UpdatedDate, IsDeleted, CreatedByUser, UpdatedByUser)
                SELECT account.Id,
                       account.AccountValue,
                       '2026-08-24 20:32:19.0000000',
                       '2026-08-24 20:32:19.0000000',
                       NULL,
                       0,
                       account.CreatedByUser,
                       account.UpdatedByUser
                FROM BankAccount account
                WHERE NOT EXISTS (
                    SELECT 1 FROM BankAccountLedgerBaseline baseline
                    WHERE baseline.BankAccountId = account.Id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BankAccountLedgerBaseline");

            migrationBuilder.DropTable(
                name: "BankAccountTransaction");

            migrationBuilder.DropColumn(
                name: "RequiresBankAccountTransaction",
                table: "Transfer");

            migrationBuilder.DropColumn(
                name: "RequiresBankAccountTransaction",
                table: "Salaries");

            migrationBuilder.DropColumn(
                name: "RequiresBankAccountTransaction",
                table: "Installment");

            migrationBuilder.DropColumn(
                name: "RequiresBankAccountTransaction",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "RequiresBankAccountTransaction",
                table: "ChequeSettlementJournal");

            migrationBuilder.DropColumn(
                name: "RequiresBankAccountTransaction",
                table: "Cash");
        }
    }
}
