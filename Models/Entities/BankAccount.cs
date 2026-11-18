using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("BankAccount")]

    public class BankAccounts : BaseModel, IConcurrencyTracked
    {
        public Guid Version { get; set; } = Guid.NewGuid();
        public string AccountName { get; set; }
        public decimal AccountValue { get; set; }

    }
}
