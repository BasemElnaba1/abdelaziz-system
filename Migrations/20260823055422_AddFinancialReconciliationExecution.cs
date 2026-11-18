using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddFinancialReconciliationExecution : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_FinancialReconciliationCase_ReviewLifecycle",
                table: "FinancialReconciliationCase");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FinancialReconciliationCase_Status",
                table: "FinancialReconciliationCase");

            migrationBuilder.AddColumn<DateTime>(
                name: "ProposedReturnDate",
                table: "FinancialReconciliationCase",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProposedReturnReason",
                table: "FinancialReconciliationCase",
                type: "TEXT",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ProposedSettlementDate",
                table: "FinancialReconciliationCase",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SnapshotChequeCollectedDate",
                table: "FinancialReconciliationCase",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SnapshotChequeReturnReason",
                table: "FinancialReconciliationCase",
                type: "TEXT",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "SnapshotChequeReturnedDate",
                table: "FinancialReconciliationCase",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SnapshotChequeSentToBankDate",
                table: "FinancialReconciliationCase",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SnapshotExecutionFactsCaptured",
                table: "FinancialReconciliationCase",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "FinancialReconciliationExecution",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FinancialReconciliationCaseId = table.Column<int>(type: "INTEGER", nullable: false),
                    PaymentId = table.Column<int>(type: "INTEGER", nullable: false),
                    ChequeId = table.Column<int>(type: "INTEGER", nullable: true),
                    BankAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    Decision = table.Column<int>(type: "INTEGER", nullable: false),
                    FinancialOutcome = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ConfirmedSettlementDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ConfirmedReturnDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ConfirmedReturnReason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    SettlementJournalId = table.Column<int>(type: "INTEGER", nullable: true),
                    PaymentStateBefore = table.Column<int>(type: "INTEGER", nullable: false),
                    PaymentStateAfter = table.Column<int>(type: "INTEGER", nullable: false),
                    ChequeStatusBefore = table.Column<int>(type: "INTEGER", nullable: true),
                    ChequeStatusAfter = table.Column<int>(type: "INTEGER", nullable: true),
                    BankBalanceBefore = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    BankBalanceAfter = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    ExecutedDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ExecutedByUser = table.Column<string>(type: "TEXT", maxLength: 450, nullable: false),
                    CreateDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUser = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUser = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialReconciliationExecution", x => x.Id);
                    table.CheckConstraint("CK_FinancialReconciliationExecution_Amount", "Amount >= 0");
                    table.CheckConstraint("CK_FinancialReconciliationExecution_DecisionOutcome", "(Decision = 1 AND FinancialOutcome = 0) OR (Decision = 2 AND FinancialOutcome = 1) OR (Decision = 3 AND FinancialOutcome = 2) OR (Decision = 4 AND FinancialOutcome = 3)");
                    table.CheckConstraint("CK_FinancialReconciliationExecution_EvidenceShape", "(FinancialOutcome = 0 AND ConfirmedSettlementDate IS NOT NULL AND BankAccountId IS NOT NULL AND SettlementJournalId IS NULL AND ConfirmedReturnDate IS NULL AND ConfirmedReturnReason = '' AND BankBalanceBefore IS NULL AND BankBalanceAfter IS NULL) OR (FinancialOutcome = 1 AND ConfirmedSettlementDate IS NOT NULL AND BankAccountId IS NOT NULL AND SettlementJournalId IS NOT NULL AND ConfirmedReturnDate IS NULL AND ConfirmedReturnReason = '' AND BankBalanceBefore IS NOT NULL AND BankBalanceAfter IS NOT NULL) OR (FinancialOutcome = 2 AND ConfirmedSettlementDate IS NULL AND BankAccountId IS NULL AND SettlementJournalId IS NULL AND ConfirmedReturnDate IS NOT NULL AND ConfirmedReturnReason <> '' AND BankBalanceBefore IS NULL AND BankBalanceAfter IS NULL) OR (FinancialOutcome = 3 AND ConfirmedSettlementDate IS NULL AND BankAccountId IS NULL AND SettlementJournalId IS NULL AND ConfirmedReturnDate IS NULL AND ConfirmedReturnReason = '' AND BankBalanceBefore IS NULL AND BankBalanceAfter IS NULL)");
                    table.CheckConstraint("CK_FinancialReconciliationExecution_Outcome", "FinancialOutcome BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationExecution_AspNetUsers_CreatedByUser",
                        column: x => x.CreatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationExecution_AspNetUsers_UpdatedByUser",
                        column: x => x.UpdatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationExecution_BankAccount_BankAccountId",
                        column: x => x.BankAccountId,
                        principalTable: "BankAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationExecution_ChequeSettlementJournal_SettlementJournalId",
                        column: x => x.SettlementJournalId,
                        principalTable: "ChequeSettlementJournal",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationExecution_Cheque_ChequeId",
                        column: x => x.ChequeId,
                        principalTable: "Cheque",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationExecution_FinancialReconciliationCase_FinancialReconciliationCaseId",
                        column: x => x.FinancialReconciliationCaseId,
                        principalTable: "FinancialReconciliationCase",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationExecution_Payment_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_FinancialReconciliationCase_ReviewLifecycle",
                table: "FinancialReconciliationCase",
                sql: "(Status = 0 AND SubmittedDate IS NULL AND ApprovedDate IS NULL AND RejectedDate IS NULL AND CancelledDate IS NULL) OR (Status = 1 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND ApprovedDate IS NULL AND RejectedDate IS NULL AND CancelledDate IS NULL) OR (Status = 2 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND ApprovedDate IS NOT NULL AND ApprovedByUser IS NOT NULL AND RejectedDate IS NULL AND CancelledDate IS NULL) OR (Status = 3 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND RejectedDate IS NOT NULL AND RejectedByUser IS NOT NULL AND RejectionReason <> '' AND ApprovedDate IS NULL AND CancelledDate IS NULL) OR (Status = 4 AND CancelledDate IS NOT NULL AND CancelledByUser IS NOT NULL AND SubmittedDate IS NULL AND ApprovedDate IS NULL AND RejectedDate IS NULL) OR (Status = 5 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND ApprovedDate IS NOT NULL AND ApprovedByUser IS NOT NULL AND RejectedDate IS NULL AND CancelledDate IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_FinancialReconciliationCase_Status",
                table: "FinancialReconciliationCase",
                sql: "Status BETWEEN 0 AND 5");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationExecution_BankAccountId",
                table: "FinancialReconciliationExecution",
                column: "BankAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationExecution_ChequeId",
                table: "FinancialReconciliationExecution",
                column: "ChequeId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationExecution_CreatedByUser",
                table: "FinancialReconciliationExecution",
                column: "CreatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationExecution_FinancialReconciliationCaseId",
                table: "FinancialReconciliationExecution",
                column: "FinancialReconciliationCaseId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationExecution_PaymentId_ExecutedDate",
                table: "FinancialReconciliationExecution",
                columns: new[] { "PaymentId", "ExecutedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationExecution_SettlementJournalId",
                table: "FinancialReconciliationExecution",
                column: "SettlementJournalId",
                unique: true,
                filter: "SettlementJournalId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationExecution_UpdatedByUser",
                table: "FinancialReconciliationExecution",
                column: "UpdatedByUser");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FinancialReconciliationExecution");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FinancialReconciliationCase_ReviewLifecycle",
                table: "FinancialReconciliationCase");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FinancialReconciliationCase_Status",
                table: "FinancialReconciliationCase");

            migrationBuilder.DropColumn(
                name: "ProposedReturnDate",
                table: "FinancialReconciliationCase");

            migrationBuilder.DropColumn(
                name: "ProposedReturnReason",
                table: "FinancialReconciliationCase");

            migrationBuilder.DropColumn(
                name: "ProposedSettlementDate",
                table: "FinancialReconciliationCase");

            migrationBuilder.DropColumn(
                name: "SnapshotChequeCollectedDate",
                table: "FinancialReconciliationCase");

            migrationBuilder.DropColumn(
                name: "SnapshotChequeReturnReason",
                table: "FinancialReconciliationCase");

            migrationBuilder.DropColumn(
                name: "SnapshotChequeReturnedDate",
                table: "FinancialReconciliationCase");

            migrationBuilder.DropColumn(
                name: "SnapshotChequeSentToBankDate",
                table: "FinancialReconciliationCase");

            migrationBuilder.DropColumn(
                name: "SnapshotExecutionFactsCaptured",
                table: "FinancialReconciliationCase");

            migrationBuilder.AddCheckConstraint(
                name: "CK_FinancialReconciliationCase_ReviewLifecycle",
                table: "FinancialReconciliationCase",
                sql: "(Status = 0 AND SubmittedDate IS NULL AND ApprovedDate IS NULL AND RejectedDate IS NULL AND CancelledDate IS NULL) OR (Status = 1 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND ApprovedDate IS NULL AND RejectedDate IS NULL AND CancelledDate IS NULL) OR (Status = 2 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND ApprovedDate IS NOT NULL AND ApprovedByUser IS NOT NULL AND RejectedDate IS NULL AND CancelledDate IS NULL) OR (Status = 3 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND RejectedDate IS NOT NULL AND RejectedByUser IS NOT NULL AND RejectionReason <> '' AND ApprovedDate IS NULL AND CancelledDate IS NULL) OR (Status = 4 AND CancelledDate IS NOT NULL AND CancelledByUser IS NOT NULL AND SubmittedDate IS NULL AND ApprovedDate IS NULL AND RejectedDate IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_FinancialReconciliationCase_Status",
                table: "FinancialReconciliationCase",
                sql: "Status BETWEEN 0 AND 4");
        }
    }
}
