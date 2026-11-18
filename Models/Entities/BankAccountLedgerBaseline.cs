using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities;

[Table("BankAccountLedgerBaseline")]
public sealed class BankAccountLedgerBaseline : BaseModel
{
    [ForeignKey(nameof(BankAccount))]
    public int BankAccountId { get; set; }
    public BankAccounts BankAccount { get; set; } = null!;

    public decimal OpeningBalance { get; set; }

    [DataType(DataType.DateTime)]
    public DateTime ActivatedDate { get; set; }
}
