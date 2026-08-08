using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;


namespace HossamFullAuth.Models.Entities
{
    [Table("Investment")]
    public class Investment : BaseModel
    {
        public string Name { get; set; }
        [ForeignKey("Owner")] public int OwnerId { get; set; }

        public Owner Owner { get; set; }
        [ForeignKey("BankAccounts")] public int BankAccountsId { get; set; }

        public BankAccounts BankAccounts { get; set; }
        public decimal Amount { get; set; }
        public int NoOfInstallments { get; set; }
        public ICollection<Installment> Installments { get; set; }

        public Investment()
        {
            // ReSharper disable once VirtualMemberCallInConstructor
            Installments = new HashSet<Installment>();
        }
    }
}