using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Cash")]
    public class Cash : BaseModel
    {
        [DataType(DataType.Date)] public DateTime ReceivedDate { get; set; }
        [DataType(DataType.Date)] public DateTime? DateInsideAccount { get; set; }
        public decimal Amount { get; set; }
        public bool RequiresBankAccountTransaction { get; set; }
        public string BankStateAtt { get; set; }
        public string DepositRecAtt { get; set; }


    }
}
