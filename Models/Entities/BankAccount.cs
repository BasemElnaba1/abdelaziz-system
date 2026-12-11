using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities
{
    [Table("BankAccount")]
    public class BankAccounts : BaseModel, IConcurrencyTracked
    {
        public Guid Version { get; set; } = Guid.NewGuid();
        public string AccountName { get; set; } = string.Empty;
        public decimal AccountValue { get; set; }
        public PropertyAccountType AccountType { get; set; } = PropertyAccountType.Bank;

        [StringLength(150)]
        public string BankName { get; set; } = string.Empty;

        [StringLength(100)]
        public string AccountNumberOrIban { get; set; } = string.Empty;

        [StringLength(150)]
        public string Branch { get; set; } = string.Empty;
    }
}
