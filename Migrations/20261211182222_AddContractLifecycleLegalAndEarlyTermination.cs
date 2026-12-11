using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddContractLifecycleLegalAndEarlyTermination : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ScheduledInstallment_Status",
                table: "ScheduledInstallment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payment_Method",
                table: "Payment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque");

            migrationBuilder.AddColumn<int>(
                name: "LegalCaseId",
                table: "ScheduledInstallment",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VoidReason",
                table: "ScheduledInstallment",
                type: "TEXT",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "VoidedAt",
                table: "ScheduledInstallment",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LegalCaseId",
                table: "Payment",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ParentPaymentId",
                table: "Payment",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VoidReason",
                table: "Payment",
                type: "TEXT",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "VoidedAt",
                table: "Payment",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ActualTerminationDate",
                table: "Contract",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TerminationReason",
                table: "Contract",
                type: "TEXT",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "LegalCase",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Version = table.Column<Guid>(type: "TEXT", nullable: false),
                    ContractId = table.Column<int>(type: "INTEGER", nullable: false),
                    CaseNumber = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false, defaultValue: ""),
                    OpenedDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    FrozenTotalSnapshot = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    RecoveredAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    BadDebtAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    JudgmentDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    JudgmentSummary = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false, defaultValue: ""),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false, defaultValue: ""),
                    ClosedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    UnitReleasedAtEscalation = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: false, defaultValue: ""),
                    CreateDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUser = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUser = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegalCase", x => x.Id);
                    table.CheckConstraint("CK_LegalCase_Amounts", "FrozenTotalSnapshot >= 0 AND RecoveredAmount >= 0 AND BadDebtAmount >= 0");
                    table.CheckConstraint("CK_LegalCase_Status", "Status IN (0, 1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_LegalCase_AspNetUsers_CreatedByUser",
                        column: x => x.CreatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LegalCase_AspNetUsers_UpdatedByUser",
                        column: x => x.UpdatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LegalCase_Contract_ContractId",
                        column: x => x.ContractId,
                        principalTable: "Contract",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledInstallment_LegalCaseId",
                table: "ScheduledInstallment",
                column: "LegalCaseId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ScheduledInstallment_Status",
                table: "ScheduledInstallment",
                sql: "Status IN (0, 1, 2, 3, 4, 5)");

            migrationBuilder.CreateIndex(
                name: "IX_Payment_LegalCaseId",
                table: "Payment",
                column: "LegalCaseId");

            migrationBuilder.CreateIndex(
                name: "IX_Payment_ParentPaymentId",
                table: "Payment",
                column: "ParentPaymentId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payment_Method",
                table: "Payment",
                sql: "(TypeOfPayment = 0 AND TransferId IS NULL AND CashId IS NULL AND (State IN (1, 4, 5, 6) OR ChqeueId IS NOT NULL)) OR (TypeOfPayment = 1 AND ChqeueId IS NULL AND CashId IS NULL AND (State IN (1, 4, 5, 6) OR TransferId IS NOT NULL)) OR (TypeOfPayment = 2 AND ChqeueId IS NULL AND TransferId IS NULL AND (State IN (1, 4, 5, 6) OR CashId IS NOT NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque",
                sql: "(Status = 0 AND ReturnedDate IS NULL) OR (Status = 1 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND (ReturnedDate IS NULL OR (DepositAttemptCount >= 2 AND ReturnReason <> ''))) OR (Status = 2 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NOT NULL AND (ReturnedDate IS NULL OR (ReturnedDate <= DateOfCollect AND ReturnReason <> ''))) OR (Status = 3 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '') OR (Status = 4 AND DateInsideAccount IS NOT NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '') OR (Status = 5 AND ReturnedDate IS NOT NULL AND ReturnReason <> '') OR (Status = 6)");

            migrationBuilder.CreateIndex(
                name: "IX_LegalCase_ContractId",
                table: "LegalCase",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_LegalCase_CreatedByUser",
                table: "LegalCase",
                column: "CreatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_LegalCase_Status",
                table: "LegalCase",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_LegalCase_UpdatedByUser",
                table: "LegalCase",
                column: "UpdatedByUser");

            migrationBuilder.AddForeignKey(
                name: "FK_Payment_LegalCase_LegalCaseId",
                table: "Payment",
                column: "LegalCaseId",
                principalTable: "LegalCase",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payment_Payment_ParentPaymentId",
                table: "Payment",
                column: "ParentPaymentId",
                principalTable: "Payment",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ScheduledInstallment_LegalCase_LegalCaseId",
                table: "ScheduledInstallment",
                column: "LegalCaseId",
                principalTable: "LegalCase",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payment_LegalCase_LegalCaseId",
                table: "Payment");

            migrationBuilder.DropForeignKey(
                name: "FK_Payment_Payment_ParentPaymentId",
                table: "Payment");

            migrationBuilder.DropForeignKey(
                name: "FK_ScheduledInstallment_LegalCase_LegalCaseId",
                table: "ScheduledInstallment");

            migrationBuilder.DropTable(
                name: "LegalCase");

            migrationBuilder.DropIndex(
                name: "IX_ScheduledInstallment_LegalCaseId",
                table: "ScheduledInstallment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ScheduledInstallment_Status",
                table: "ScheduledInstallment");

            migrationBuilder.DropIndex(
                name: "IX_Payment_LegalCaseId",
                table: "Payment");

            migrationBuilder.DropIndex(
                name: "IX_Payment_ParentPaymentId",
                table: "Payment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payment_Method",
                table: "Payment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque");

            migrationBuilder.DropColumn(
                name: "LegalCaseId",
                table: "ScheduledInstallment");

            migrationBuilder.DropColumn(
                name: "VoidReason",
                table: "ScheduledInstallment");

            migrationBuilder.DropColumn(
                name: "VoidedAt",
                table: "ScheduledInstallment");

            migrationBuilder.DropColumn(
                name: "LegalCaseId",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "ParentPaymentId",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "VoidReason",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "VoidedAt",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "ActualTerminationDate",
                table: "Contract");

            migrationBuilder.DropColumn(
                name: "TerminationReason",
                table: "Contract");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ScheduledInstallment_Status",
                table: "ScheduledInstallment",
                sql: "Status IN (0, 1, 2)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payment_Method",
                table: "Payment",
                sql: "(TypeOfPayment = 0 AND TransferId IS NULL AND CashId IS NULL AND (State = 1 OR ChqeueId IS NOT NULL)) OR (TypeOfPayment = 1 AND ChqeueId IS NULL AND CashId IS NULL AND (State = 1 OR TransferId IS NOT NULL)) OR (TypeOfPayment = 2 AND ChqeueId IS NULL AND TransferId IS NULL AND (State = 1 OR CashId IS NOT NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque",
                sql: "(Status = 0 AND ReturnedDate IS NULL) OR (Status = 1 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND (ReturnedDate IS NULL OR (DepositAttemptCount >= 2 AND ReturnReason <> ''))) OR (Status = 2 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NOT NULL AND (ReturnedDate IS NULL OR (ReturnedDate <= DateOfCollect AND ReturnReason <> ''))) OR (Status = 3 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '') OR (Status = 4 AND DateInsideAccount IS NOT NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '') OR (Status = 5 AND ReturnedDate IS NOT NULL AND ReturnReason <> '')");
        }
    }
}
