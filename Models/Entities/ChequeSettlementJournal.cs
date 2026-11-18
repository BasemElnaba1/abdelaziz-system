using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities;

[Table("ChequeSettlementJournal")]
public sealed class ChequeSettlementJournal : BaseModel, IConcurrencyTracked
{
    public Guid Version { get; set; } = Guid.NewGuid();

    [ForeignKey(nameof(Cheque))]
    public int ChequeId { get; set; }
    public Cheque Cheque { get; set; } = null!;

    [ForeignKey(nameof(Payment))]
    public int PaymentId { get; set; }
    public Payment Payment { get; set; } = null!;

    [ForeignKey(nameof(BankAccount))]
    public int BankAccountId { get; set; }
    public BankAccounts BankAccount { get; set; } = null!;

    public decimal Amount { get; set; }
    public bool RequiresBankAccountTransaction { get; set; }
    public ChequeSettlementType SettlementType { get; set; } = ChequeSettlementType.Clearance;

    [DataType(DataType.Date)]
    public DateTime SettlementDate { get; set; }
}
