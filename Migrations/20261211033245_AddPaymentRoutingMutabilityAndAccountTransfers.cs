using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentRoutingMutabilityAndAccountTransfers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PropertyBankAccount_BankAccountId",
                table: "PropertyBankAccount");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BankAccountTransaction_DirectionByType",
                table: "BankAccountTransaction");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BankAccountTransaction_Source",
                table: "BankAccountTransaction");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BankAccountTransaction_Type",
                table: "BankAccountTransaction");

            migrationBuilder.AddColumn<string>(
                name: "ReferenceNumber",
                table: "Transfer",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "RoutingRole",
                table: "PropertyBankAccount",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ScheduledTransferReference",
                table: "Payment",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "TargetAccountId",
                table: "Payment",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AccountTransferId",
                table: "BankAccountTransaction",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AccountNumberOrIban",
                table: "BankAccount",
                type: "TEXT",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "AccountType",
                table: "BankAccount",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "BankName",
                table: "BankAccount",
                type: "TEXT",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Branch",
                table: "BankAccount",
                type: "TEXT",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "AccountTransfer",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Version = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: true),
                    FromAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                    ToAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TransferDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ReferenceNumber = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    AttachmentPath = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ReversedBy = table.Column<string>(type: "TEXT", maxLength: 450, nullable: true),
                    ReversedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReversalReason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    CreateDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUser = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUser = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountTransfer", x => x.Id);
                    table.CheckConstraint("CK_AccountTransfer_Amount", "Amount > 0");
                    table.CheckConstraint("CK_AccountTransfer_DifferentAccounts", "FromAccountId <> ToAccountId");
                    table.CheckConstraint("CK_AccountTransfer_Reversal", "(Status = 0 AND ReversedAt IS NULL) OR (Status = 1 AND ReversedAt IS NOT NULL AND ReversalReason <> '')");
                    table.CheckConstraint("CK_AccountTransfer_Status", "Status IN (0, 1)");
                    table.ForeignKey(
                        name: "FK_AccountTransfer_AspNetUsers_CreatedByUser",
                        column: x => x.CreatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountTransfer_AspNetUsers_UpdatedByUser",
                        column: x => x.UpdatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountTransfer_BankAccount_FromAccountId",
                        column: x => x.FromAccountId,
                        principalTable: "BankAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountTransfer_BankAccount_ToAccountId",
                        column: x => x.ToAccountId,
                        principalTable: "BankAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountTransfer_Project_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Project",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql(
                """
                UPDATE PropertyBankAccount
                SET RoutingRole = CASE
                    WHEN AccountType = 1 THEN 1
                    WHEN IsDefault = 1 THEN 0
                    ELSE 2
                END;

                UPDATE BankAccount
                SET AccountType = 1
                WHERE Id IN (
                    SELECT BankAccountId
                    FROM PropertyBankAccount
                    WHERE IsDeleted = 0 AND AccountType = 1
                );

                UPDATE PropertyBankAccount
                SET IsActive = 0
                WHERE IsDeleted = 0
                  AND IsActive = 1
                  AND RoutingRole = 1
                  AND Id NOT IN (
                      SELECT MIN(Id)
                      FROM PropertyBankAccount
                      WHERE IsDeleted = 0 AND IsActive = 1 AND RoutingRole = 1
                      GROUP BY ProjectId
                  );

                UPDATE Payment
                SET TargetAccountId = (
                    SELECT t.BankAccountId
                    FROM BankAccountTransaction t
                    WHERE t.PaymentId = Payment.Id
                      AND t.TransactionType IN (10, 11, 12, 13)
                    ORDER BY t.Id DESC
                    LIMIT 1
                )
                WHERE TargetAccountId IS NULL
                  AND EXISTS (
                      SELECT 1
                      FROM BankAccountTransaction t
                      WHERE t.PaymentId = Payment.Id
                        AND t.TransactionType IN (10, 11, 12, 13)
                  );
                """);

            migrationBuilder.CreateIndex(
                name: "IX_PropertyBankAccount_BankAccountId",
                table: "PropertyBankAccount",
                column: "BankAccountId",
                unique: true,
                filter: "IsDeleted = 0 AND IsActive = 1 AND RoutingRole = 1");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyBankAccount_ProjectId_RoutingRole",
                table: "PropertyBankAccount",
                columns: new[] { "ProjectId", "RoutingRole" },
                unique: true,
                filter: "IsDeleted = 0 AND IsActive = 1 AND RoutingRole = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PropertyBankAccount_RoleMatchesType",
                table: "PropertyBankAccount",
                sql: "(RoutingRole = 1 AND AccountType = 1) OR (RoutingRole IN (0, 2) AND AccountType = 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PropertyBankAccount_RoutingRole",
                table: "PropertyBankAccount",
                sql: "RoutingRole IN (0, 1, 2)");

            migrationBuilder.CreateIndex(
                name: "IX_Payment_TargetAccountId",
                table: "Payment",
                column: "TargetAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccountTransaction_AccountTransferId_TransactionType",
                table: "BankAccountTransaction",
                columns: new[] { "AccountTransferId", "TransactionType" },
                unique: true,
                filter: "AccountTransferId IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BankAccountTransaction_DirectionByType",
                table: "BankAccountTransaction",
                sql: "(TransactionType IN (1, 10, 11, 12, 13, 14, 15, 16, 17, 21, 42, 51, 52) AND Direction = 1) OR (TransactionType IN (20, 30, 40, 41, 50, 53) AND Direction = 2)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BankAccountTransaction_Source",
                table: "BankAccountTransaction",
                sql: "(TransactionType = 1 AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR (TransactionType = 10 AND PaymentId IS NOT NULL AND CashId IS NOT NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR (TransactionType = 11 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NOT NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR (TransactionType = 12 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NOT NULL AND ChequeSettlementJournalId IS NOT NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR (TransactionType = 13 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NOT NULL AND ChequeSettlementJournalId IS NOT NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NOT NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR (TransactionType IN (14, 15, 16) AND ChequeSettlementId IS NOT NULL AND ChequeId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR (TransactionType = 17 AND PaymentTransactionId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND AccountTransferId IS NULL) OR (TransactionType IN (20, 21) AND ExpenseId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR (TransactionType = 30 AND SalaryId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR (TransactionType IN (40, 41, 42) AND InstallmentId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR (TransactionType IN (50, 51, 52, 53) AND AccountTransferId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BankAccountTransaction_Type",
                table: "BankAccountTransaction",
                sql: "TransactionType IN (1, 10, 11, 12, 13, 14, 15, 16, 17, 20, 21, 30, 40, 41, 42, 50, 51, 52, 53)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BankAccount_AccountType",
                table: "BankAccount",
                sql: "AccountType IN (0, 1)");

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransfer_CreatedByUser",
                table: "AccountTransfer",
                column: "CreatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransfer_FromAccountId",
                table: "AccountTransfer",
                column: "FromAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransfer_ProjectId",
                table: "AccountTransfer",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransfer_ToAccountId",
                table: "AccountTransfer",
                column: "ToAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransfer_TransferDate_Status",
                table: "AccountTransfer",
                columns: new[] { "TransferDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransfer_UpdatedByUser",
                table: "AccountTransfer",
                column: "UpdatedByUser");

            migrationBuilder.AddForeignKey(
                name: "FK_BankAccountTransaction_AccountTransfer_AccountTransferId",
                table: "BankAccountTransaction",
                column: "AccountTransferId",
                principalTable: "AccountTransfer",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payment_BankAccount_TargetAccountId",
                table: "Payment",
                column: "TargetAccountId",
                principalTable: "BankAccount",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BankAccountTransaction_AccountTransfer_AccountTransferId",
                table: "BankAccountTransaction");

            migrationBuilder.DropForeignKey(
                name: "FK_Payment_BankAccount_TargetAccountId",
                table: "Payment");

            migrationBuilder.DropTable(
                name: "AccountTransfer");

            migrationBuilder.DropIndex(
                name: "IX_PropertyBankAccount_BankAccountId",
                table: "PropertyBankAccount");

            migrationBuilder.DropIndex(
                name: "IX_PropertyBankAccount_ProjectId_RoutingRole",
                table: "PropertyBankAccount");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PropertyBankAccount_RoleMatchesType",
                table: "PropertyBankAccount");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PropertyBankAccount_RoutingRole",
                table: "PropertyBankAccount");

            migrationBuilder.DropIndex(
                name: "IX_Payment_TargetAccountId",
                table: "Payment");

            migrationBuilder.DropIndex(
                name: "IX_BankAccountTransaction_AccountTransferId_TransactionType",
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

            migrationBuilder.DropCheckConstraint(
                name: "CK_BankAccount_AccountType",
                table: "BankAccount");

            migrationBuilder.DropColumn(
                name: "ReferenceNumber",
                table: "Transfer");

            migrationBuilder.DropColumn(
                name: "RoutingRole",
                table: "PropertyBankAccount");

            migrationBuilder.DropColumn(
                name: "ScheduledTransferReference",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "TargetAccountId",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "AccountTransferId",
                table: "BankAccountTransaction");

            migrationBuilder.DropColumn(
                name: "AccountNumberOrIban",
                table: "BankAccount");

            migrationBuilder.DropColumn(
                name: "AccountType",
                table: "BankAccount");

            migrationBuilder.DropColumn(
                name: "BankName",
                table: "BankAccount");

            migrationBuilder.DropColumn(
                name: "Branch",
                table: "BankAccount");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyBankAccount_BankAccountId",
                table: "PropertyBankAccount",
                column: "BankAccountId");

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
        }
    }
}
