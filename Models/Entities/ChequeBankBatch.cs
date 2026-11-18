using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities;

[Table("ChequeBankBatch")]
public class ChequeBankBatch : BaseModel, IConcurrencyTracked
{
    public Guid Version { get; set; } = Guid.NewGuid();

    [Required, StringLength(40)]
    public string BatchNumber { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    public DateTime SubmissionDate { get; set; }

    [StringLength(1000)]
    public string Notes { get; set; } = string.Empty;

    [StringLength(150)]
    public string BankReceiptReference { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    public DateTime? BankReceiptDate { get; set; }

    [StringLength(500)]
    public string BankReceiptAttachment { get; set; } = string.Empty;

    [ForeignKey(nameof(BankAccounts))]
    public int BankAccountsId { get; set; }

    public BankAccounts BankAccounts { get; set; } = null!;
    public ICollection<Cheque> Cheques { get; set; } = new HashSet<Cheque>();
}
