using HossamFullAuth.Models.Enums;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Payment")]
    public class Payment : BaseModel
    {
        public string Notes { get; set; }
        [DataType(DataType.Date)]
        public DateTime Date { get; set; }
        public decimal Amount { get; set; }
        public State State { get; set; }

        public PaymentType Type { get; set; }
        public TypeOfPayment TypeOfPayment { get; set; }
        //----------------
        [ForeignKey("Contract")]
        public int ContractId { get; set; }
        public Contract Contract { get; set; }
        [ForeignKey("Chqeue")]
        public int? ChqeueId { get; set; }
        public virtual Cheque Chqeue { get; set; }
        //---------------

        [ForeignKey("Transfer")]
        public int? TransferId { get; set; }
        public virtual Transfer Transfer { get; set; }
        //---------------

        [ForeignKey("Cash")]
        public int? CashId { get; set; }
        public virtual Cash Cash { get; set; }
        //[ForeignKey("Bill")]
        //public int BillId { get; set; }
        //public Bill Bill { get; set; }
    }
}