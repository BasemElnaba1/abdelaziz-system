using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentsCollectionsDecoupledSchema : Migration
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

            migrationBuilder.AddColumn<int>(
                name: "PaymentTransactionId",
                table: "BankAccountTransaction",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PropertyBankAccount",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Version = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: false),
                    BankAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                    BankName = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    AccountName = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    AccountNumberOrIban = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Branch = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsDefault = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreateDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUser = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUser = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyBankAccount", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PropertyBankAccount_AspNetUsers_CreatedByUser",
                        column: x => x.CreatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropertyBankAccount_AspNetUsers_UpdatedByUser",
                        column: x => x.UpdatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropertyBankAccount_BankAccount_BankAccountId",
                        column: x => x.BankAccountId,
                        principalTable: "BankAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropertyBankAccount_Project_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Project",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ScheduledInstallment",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Version = table.Column<Guid>(type: "TEXT", nullable: false),
                    ContractId = table.Column<int>(type: "INTEGER", nullable: false),
                    LegacyPaymentId = table.Column<int>(type: "INTEGER", nullable: true),
                    InstallmentNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    DueDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    PaidAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    CreateDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUser = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUser = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduledInstallment", x => x.Id);
                    table.CheckConstraint("CK_ScheduledInstallment_Amount", "Amount >= 0");
                    table.CheckConstraint("CK_ScheduledInstallment_PaidAmount", "PaidAmount >= 0");
                    table.CheckConstraint("CK_ScheduledInstallment_Status", "Status IN (0, 1, 2)");
                    table.ForeignKey(
                        name: "FK_ScheduledInstallment_AspNetUsers_CreatedByUser",
                        column: x => x.CreatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduledInstallment_AspNetUsers_UpdatedByUser",
                        column: x => x.UpdatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduledInstallment_Contract_ContractId",
                        column: x => x.ContractId,
                        principalTable: "Contract",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduledInstallment_Payment_LegacyPaymentId",
                        column: x => x.LegacyPaymentId,
                        principalTable: "Payment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentTransaction",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Version = table.Column<Guid>(type: "TEXT", nullable: false),
                    ScheduledInstallmentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Method = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TransactionDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ReceiptNumber = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    ReferenceNumber = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    PropertyBankAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    ChequeId = table.Column<int>(type: "INTEGER", nullable: true),
                    ChequeNumber = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    ChequeBankName = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    ChequeDueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReturnedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReturnReason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    ReplacedByTransactionId = table.Column<int>(type: "INTEGER", nullable: true),
                    RequiresBankAccountTransaction = table.Column<bool>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    CreateDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUser = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUser = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentTransaction", x => x.Id);
                    table.CheckConstraint("CK_PaymentTransaction_Amount", "Amount > 0");
                    table.CheckConstraint("CK_PaymentTransaction_Method", "Method IN (0, 1, 2)");
                    table.CheckConstraint("CK_PaymentTransaction_Status", "Status IN (0, 1, 2, 3, 4)");
                    table.ForeignKey(
                        name: "FK_PaymentTransaction_AspNetUsers_CreatedByUser",
                        column: x => x.CreatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransaction_AspNetUsers_UpdatedByUser",
                        column: x => x.UpdatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransaction_Cheque_ChequeId",
                        column: x => x.ChequeId,
                        principalTable: "Cheque",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransaction_PaymentTransaction_ReplacedByTransactionId",
                        column: x => x.ReplacedByTransactionId,
                        principalTable: "PaymentTransaction",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransaction_PropertyBankAccount_PropertyBankAccountId",
                        column: x => x.PropertyBankAccountId,
                        principalTable: "PropertyBankAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransaction_ScheduledInstallment_ScheduledInstallmentId",
                        column: x => x.ScheduledInstallmentId,
                        principalTable: "ScheduledInstallment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque",
                sql: "(Status = 0 AND ReturnedDate IS NULL) OR (Status = 1 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND (ReturnedDate IS NULL OR (DepositAttemptCount >= 2 AND ReturnReason <> ''))) OR (Status = 2 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NOT NULL AND (ReturnedDate IS NULL OR (ReturnedDate <= DateOfCollect AND ReturnReason <> ''))) OR (Status = 3 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '') OR (Status = 4 AND DateInsideAccount IS NOT NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '') OR (Status = 5 AND ReturnedDate IS NOT NULL AND ReturnReason <> '')");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_PaymentTransactionId",
                table: "BankAccountTransaction",
                column: "PaymentTransactionId",
                unique: true,
                filter: "PaymentTransactionId IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BankAccountTransaction_DirectionByType",
                table: "BankAccountTransaction",
                sql: "(TransactionType IN (1, 10, 11, 12, 13, 14, 15, 16, 17, 21, 42) AND Direction = 1) OR (TransactionType IN (20, 30, 40, 41) AND Direction = 2)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BankAccountTransaction_Source",
                table: "BankAccountTransaction",
                sql: "(TransactionType = 1 AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL) OR (TransactionType = 10 AND PaymentId IS NOT NULL AND CashId IS NOT NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL) OR (TransactionType = 11 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NOT NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL) OR (TransactionType = 12 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NOT NULL AND ChequeSettlementJournalId IS NOT NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL) OR (TransactionType = 13 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NOT NULL AND ChequeSettlementJournalId IS NOT NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NOT NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL) OR (TransactionType IN (14, 15, 16) AND ChequeSettlementId IS NOT NULL AND ChequeId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL) OR (TransactionType = 17 AND PaymentTransactionId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL) OR (TransactionType IN (20, 21) AND ExpenseId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL) OR (TransactionType = 30 AND SalaryId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL) OR (TransactionType IN (40, 41, 42) AND InstallmentId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND PaymentTransactionId IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BankAccountTransaction_Type",
                table: "BankAccountTransaction",
                sql: "TransactionType IN (1, 10, 11, 12, 13, 14, 15, 16, 17, 20, 21, 30, 40, 41, 42)");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_ChequeId",
                table: "PaymentTransaction",
                column: "ChequeId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_CreatedByUser",
                table: "PaymentTransaction",
                column: "CreatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_PropertyBankAccountId",
                table: "PaymentTransaction",
                column: "PropertyBankAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_ReplacedByTransactionId",
                table: "PaymentTransaction",
                column: "ReplacedByTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_ScheduledInstallmentId",
                table: "PaymentTransaction",
                column: "ScheduledInstallmentId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_UpdatedByUser",
                table: "PaymentTransaction",
                column: "UpdatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyBankAccount_BankAccountId",
                table: "PropertyBankAccount",
                column: "BankAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyBankAccount_CreatedByUser",
                table: "PropertyBankAccount",
                column: "CreatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyBankAccount_ProjectId_IsActive",
                table: "PropertyBankAccount",
                columns: new[] { "ProjectId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_PropertyBankAccount_UpdatedByUser",
                table: "PropertyBankAccount",
                column: "UpdatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledInstallment_ContractId_InstallmentNumber",
                table: "ScheduledInstallment",
                columns: new[] { "ContractId", "InstallmentNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledInstallment_CreatedByUser",
                table: "ScheduledInstallment",
                column: "CreatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledInstallment_LegacyPaymentId",
                table: "ScheduledInstallment",
                column: "LegacyPaymentId",
                unique: true,
                filter: "LegacyPaymentId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledInstallment_UpdatedByUser",
                table: "ScheduledInstallment",
                column: "UpdatedByUser");

            migrationBuilder.AddForeignKey(
                name: "FK_BankAccountTransaction_PaymentTransaction_PaymentTransactionId",
                table: "BankAccountTransaction",
                column: "PaymentTransactionId",
                principalTable: "PaymentTransaction",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BankAccountTransaction_PaymentTransaction_PaymentTransactionId",
                table: "BankAccountTransaction");

            migrationBuilder.DropTable(
                name: "PaymentTransaction");

            migrationBuilder.DropTable(
                name: "PropertyBankAccount");

            migrationBuilder.DropTable(
                name: "ScheduledInstallment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque");

            migrationBuilder.DropIndex(
                name: "IX_BankAccountTransaction_PaymentTransactionId",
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
                name: "PaymentTransactionId",
                table: "BankAccountTransaction");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque",
                sql: "(Status = 0 AND ReturnedDate IS NULL) OR (Status = 1 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND (ReturnedDate IS NULL OR (DepositAttemptCount >= 2 AND ReturnReason <> ''))) OR (Status = 2 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NOT NULL AND (ReturnedDate IS NULL OR (ReturnedDate <= DateOfCollect AND ReturnReason <> ''))) OR (Status = 3 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '') OR (Status = 4 AND DateInsideAccount IS NOT NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '')");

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
        }
    }
}
