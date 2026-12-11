using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities;

[Table("AccountTransfer")]
public sealed class AccountTransfer : BaseModel, IConcurrencyTracked
{
    public Guid Version { get; set; } = Guid.NewGuid();

    [ForeignKey(nameof(Project))]
    public int? ProjectId { get; set; }
    public Project? Project { get; set; }

    [ForeignKey(nameof(FromAccount))]
    public int FromAccountId { get; set; }
    public BankAccounts FromAccount { get; set; } = null!;

    [ForeignKey(nameof(ToAccount))]
    public int ToAccountId { get; set; }
    public BankAccounts ToAccount { get; set; } = null!;

    public decimal Amount { get; set; }

    [DataType(DataType.Date)]
    public DateTime TransferDate { get; set; }

    [StringLength(200)]
    public string ReferenceNumber { get; set; } = string.Empty;

    [StringLength(500)]
    public string AttachmentPath { get; set; } = string.Empty;

    [StringLength(1000)]
    public string Notes { get; set; } = string.Empty;

    public AccountTransferStatus Status { get; set; } = AccountTransferStatus.Posted;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [StringLength(450)]
    public string? ReversedBy { get; set; }

    public DateTime? ReversedAt { get; set; }

    [StringLength(1000)]
    public string ReversalReason { get; set; } = string.Empty;
}
