using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities;

[Table("BankAccountTransaction")]
public sealed class BankAccountTransaction : BaseModel
{
    [ForeignKey(nameof(BankAccount))]
    public int BankAccountId { get; set; }
    public BankAccounts BankAccount { get; set; } = null!;

    public BankAccountTransactionType TransactionType { get; set; }
    public BankAccountTransactionDirection Direction { get; set; }
    public decimal Amount { get; set; }
    public decimal BalanceBefore { get; set; }
    public decimal BalanceAfter { get; set; }

    [DataType(DataType.DateTime)]
    public DateTime TransactionDate { get; set; }

    [StringLength(500)]
    public string Description { get; set; } = string.Empty;

    public int? PaymentId { get; set; }
    public Payment? Payment { get; set; }
    public int? CashId { get; set; }
    public Cash? Cash { get; set; }
    public int? TransferId { get; set; }
    public Transfer? Transfer { get; set; }
    public int? ChequeId { get; set; }
    public Cheque? Cheque { get; set; }
    public int? ChequeSettlementJournalId { get; set; }
    public ChequeSettlementJournal? ChequeSettlementJournal { get; set; }
    public int? ChequeSettlementId { get; set; }
    public ChequeSettlement? ChequeSettlement { get; set; }
    public int? FinancialReconciliationExecutionId { get; set; }
    public FinancialReconciliationExecution? FinancialReconciliationExecution { get; set; }
    public int? ExpenseId { get; set; }
    public Expenses? Expense { get; set; }
    public int? SalaryId { get; set; }
    public Salaries? Salary { get; set; }
    public int? InstallmentId { get; set; }
    public Installment? Installment { get; set; }
    public int? PaymentTransactionId { get; set; }
    public PaymentTransaction? PaymentTransaction { get; set; }
    public int? AccountTransferId { get; set; }
    public AccountTransfer? AccountTransfer { get; set; }
}
