using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities
{
    [Table("Refunds")]//الدفعات المرتجعة

    public class Refunds : BaseModel
    {
        [DataType(DataType.Date)]
        public DateTime Date { get; set; }
        public decimal Amount { get; set; }

        public PaymentType Type { get; set; }
        [ForeignKey("Termination")]
        public int TerminationId { get; set; }
        public Termination Termination { get; set; }
        //----------------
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

    }
}