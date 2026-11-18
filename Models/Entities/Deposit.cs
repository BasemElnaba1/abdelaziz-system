using HossamFullAuth.Models.Enums;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Deposit")]
    public class Deposit:BaseModel, IConcurrencyTracked
    {
        public Guid Version { get; set; } = Guid.NewGuid();
        public DepositType DepositType { get; set; }

        //******************
        [ForeignKey("Cash")]
        public int? CashId { get; set; }
        public Cash Cash { get; set; }


        //******************
        [ForeignKey("ChequeWithOutDate")]
        public int? ChequeWithOutDateId { get; set; }
        public ChequeWithOutDate ChequeWithOutDate { get; set; }

        //******************
        [ForeignKey("Cheque")]
        public int? ChequeId { get; set; }
        public Cheque Cheque { get; set; }

        // ReSharper disable once RedundantDefaultMemberInitializer
        public bool InsideAccount { get; set; } = false;
        //الاصلاحات
        [Range(0,double.MaxValue)]
        // ReSharper disable once RedundantDefaultMemberInitializer
        public decimal Reforms { get; set; } = 0;
       

        //public int? ChequeId { get; set; }
        //public int? TransferId { get; set; }

        //[ForeignKey("Cheque")]

        //public virtual Cheque Cheque { get; set; }

        //[ForeignKey("Transfer")]
        //public virtual Transfer Transfer { get; set; }
    }
}
