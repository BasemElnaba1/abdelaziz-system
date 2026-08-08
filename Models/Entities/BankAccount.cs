using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("BankAccount")]

    public class BankAccounts : BaseModel
    {
        public string AccountName { get; set; }
        public decimal AccountValue { get; set; }

        //relation//
        [ForeignKey("Owner")]
        public int OwnerId { get; set; }
        public Owner Owner { get; set; }
    }
}