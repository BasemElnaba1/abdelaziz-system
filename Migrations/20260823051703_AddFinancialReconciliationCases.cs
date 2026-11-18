using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddFinancialReconciliationCases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FinancialReconciliationCase",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Version = table.Column<Guid>(type: "TEXT", nullable: false),
                    PaymentId = table.Column<int>(type: "INTEGER", nullable: false),
                    ChequeId = table.Column<int>(type: "INTEGER", nullable: true),
                    IssueType = table.Column<int>(type: "INTEGER", nullable: false),
                    ProposedDecision = table.Column<int>(type: "INTEGER", nullable: false),
                    PostingKnowledge = table.Column<int>(type: "INTEGER", nullable: false),
                    ProposedBankAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    SubmittedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    SubmittedByUser = table.Column<string>(type: "TEXT", maxLength: 450, nullable: true),
                    ApprovedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ApprovedByUser = table.Column<string>(type: "TEXT", maxLength: 450, nullable: true),
                    RejectedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RejectedByUser = table.Column<string>(type: "TEXT", maxLength: 450, nullable: true),
                    RejectionReason = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    CancelledDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CancelledByUser = table.Column<string>(type: "TEXT", maxLength: 450, nullable: true),
                    SnapshotPaymentAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    SnapshotPaymentState = table.Column<int>(type: "INTEGER", nullable: false),
                    SnapshotWorkflowGeneration = table.Column<int>(type: "INTEGER", nullable: true),
                    SnapshotChequeId = table.Column<int>(type: "INTEGER", nullable: true),
                    SnapshotChequeAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    SnapshotChequeStatus = table.Column<int>(type: "INTEGER", nullable: true),
                    SnapshotChequeBankAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    SnapshotChequeBankBatchId = table.Column<int>(type: "INTEGER", nullable: true),
                    SnapshotEvaluatorStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    SnapshotEvaluatorReasonCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    SnapshotEvaluatorReason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    SnapshotSettlementJournalCount = table.Column<int>(type: "INTEGER", nullable: false),
                    SnapshotSettlementJournalFingerprint = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    CreateDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUser = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUser = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialReconciliationCase", x => x.Id);
                    table.CheckConstraint("CK_FinancialReconciliationCase_Decision", "ProposedDecision BETWEEN 0 AND 7");
                    table.CheckConstraint("CK_FinancialReconciliationCase_IssueType", "IssueType BETWEEN 0 AND 11");
                    table.CheckConstraint("CK_FinancialReconciliationCase_PostingKnowledge", "PostingKnowledge BETWEEN 0 AND 3");
                    table.CheckConstraint("CK_FinancialReconciliationCase_ReviewLifecycle", "(Status = 0 AND SubmittedDate IS NULL AND ApprovedDate IS NULL AND RejectedDate IS NULL AND CancelledDate IS NULL) OR (Status = 1 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND ApprovedDate IS NULL AND RejectedDate IS NULL AND CancelledDate IS NULL) OR (Status = 2 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND ApprovedDate IS NOT NULL AND ApprovedByUser IS NOT NULL AND RejectedDate IS NULL AND CancelledDate IS NULL) OR (Status = 3 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND RejectedDate IS NOT NULL AND RejectedByUser IS NOT NULL AND RejectionReason <> '' AND ApprovedDate IS NULL AND CancelledDate IS NULL) OR (Status = 4 AND CancelledDate IS NOT NULL AND CancelledByUser IS NOT NULL AND SubmittedDate IS NULL AND ApprovedDate IS NULL AND RejectedDate IS NULL)");
                    table.CheckConstraint("CK_FinancialReconciliationCase_SnapshotStatus", "SnapshotEvaluatorStatus = 4");
                    table.CheckConstraint("CK_FinancialReconciliationCase_Status", "Status BETWEEN 0 AND 4");
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationCase_AspNetUsers_CreatedByUser",
                        column: x => x.CreatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationCase_AspNetUsers_UpdatedByUser",
                        column: x => x.UpdatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationCase_BankAccount_ProposedBankAccountId",
                        column: x => x.ProposedBankAccountId,
                        principalTable: "BankAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationCase_Cheque_ChequeId",
                        column: x => x.ChequeId,
                        principalTable: "Cheque",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationCase_Payment_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinancialReconciliationEvidence",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ReconciliationCaseId = table.Column<int>(type: "INTEGER", nullable: false),
                    EvidenceType = table.Column<int>(type: "INTEGER", nullable: false),
                    StorageKey = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    OriginalFileName = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    CreateDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUser = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUser = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialReconciliationEvidence", x => x.Id);
                    table.CheckConstraint("CK_FinancialReconciliationEvidence_Type", "EvidenceType BETWEEN 0 AND 6");
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationEvidence_AspNetUsers_CreatedByUser",
                        column: x => x.CreatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationEvidence_AspNetUsers_UpdatedByUser",
                        column: x => x.UpdatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationEvidence_FinancialReconciliationCase_ReconciliationCaseId",
                        column: x => x.ReconciliationCaseId,
                        principalTable: "FinancialReconciliationCase",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationCase_ChequeId",
                table: "FinancialReconciliationCase",
                column: "ChequeId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationCase_CreatedByUser",
                table: "FinancialReconciliationCase",
                column: "CreatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationCase_PaymentId",
                table: "FinancialReconciliationCase",
                column: "PaymentId",
                unique: true,
                filter: "Status IN (0, 1, 2) AND IsDeleted = 0");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationCase_ProposedBankAccountId",
                table: "FinancialReconciliationCase",
                column: "ProposedBankAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationCase_Status_CreateDate",
                table: "FinancialReconciliationCase",
                columns: new[] { "Status", "CreateDate" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationCase_UpdatedByUser",
                table: "FinancialReconciliationCase",
                column: "UpdatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationEvidence_CreatedByUser",
                table: "FinancialReconciliationEvidence",
                column: "CreatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationEvidence_ReconciliationCaseId_CreateDate",
                table: "FinancialReconciliationEvidence",
                columns: new[] { "ReconciliationCaseId", "CreateDate" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationEvidence_UpdatedByUser",
                table: "FinancialReconciliationEvidence",
                column: "UpdatedByUser");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FinancialReconciliationEvidence");

            migrationBuilder.DropTable(
                name: "FinancialReconciliationCase");
        }
    }
}
