using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities;

[Table("FinancialReconciliationExecution")]
public sealed class FinancialReconciliationExecution : BaseModel
{
    [ForeignKey(nameof(ReconciliationCase))]
    public int FinancialReconciliationCaseId { get; set; }
    public FinancialReconciliationCase ReconciliationCase { get; set; } = null!;

    [ForeignKey(nameof(Payment))]
    public int PaymentId { get; set; }
    public Payment Payment { get; set; } = null!;

    [ForeignKey(nameof(Cheque))]
    public int? ChequeId { get; set; }
    public Cheque? Cheque { get; set; }

    [ForeignKey(nameof(BankAccount))]
    public int? BankAccountId { get; set; }
    public BankAccounts? BankAccount { get; set; }

    public FinancialReconciliationDecision Decision { get; set; }
    public FinancialReconciliationOutcome FinancialOutcome { get; set; }
    public decimal Amount { get; set; }
    [DataType(DataType.Date)] public DateTime? ConfirmedSettlementDate { get; set; }
    [DataType(DataType.Date)] public DateTime? ConfirmedReturnDate { get; set; }
    [StringLength(1000)] public string ConfirmedReturnReason { get; set; } = string.Empty;

    [ForeignKey(nameof(SettlementJournal))]
    public int? SettlementJournalId { get; set; }
    public ChequeSettlementJournal? SettlementJournal { get; set; }

    public State PaymentStateBefore { get; set; }
    public State PaymentStateAfter { get; set; }
    public ChequeStatus? ChequeStatusBefore { get; set; }
    public ChequeStatus? ChequeStatusAfter { get; set; }
    public decimal? BankBalanceBefore { get; set; }
    public decimal? BankBalanceAfter { get; set; }

    public DateTime ExecutedDate { get; set; }
    [Required, StringLength(450)] public string ExecutedByUser { get; set; } = string.Empty;
}
