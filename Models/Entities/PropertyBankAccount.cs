using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities;

[Table("PropertyBankAccount")]
public class PropertyBankAccount : BaseModel, IConcurrencyTracked
{
    public Guid Version { get; set; } = Guid.NewGuid();

    [ForeignKey(nameof(Project))]
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    [ForeignKey(nameof(BankAccount))]
    public int BankAccountId { get; set; }
    public BankAccounts BankAccount { get; set; } = null!;

    public PropertyAccountType AccountType { get; set; } = PropertyAccountType.Bank;

    public RoutingRole RoutingRole { get; set; } = RoutingRole.PrimaryBank;

    [StringLength(150)]
    public string BankName { get; set; } = string.Empty;

    [StringLength(150)]
    public string AccountName { get; set; } = string.Empty;

    [StringLength(100)]
    public string AccountNumberOrIban { get; set; } = string.Empty;

    [StringLength(150)]
    public string Branch { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; }
}
