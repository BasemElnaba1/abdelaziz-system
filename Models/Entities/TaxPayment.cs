using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("TaxPayment")]
    public class TaxPayment : BaseModel
    {
        [ForeignKey("Owner")] public int OwnerId { get; set; }

        public Owner Owner { get; set; }
        [DataType(DataType.Date)] public DateTime PaymentFormDate { get; set; }
        [DataType(DataType.Date)] public DateTime PaymentToDate { get; set; }

        public bool IsPay { get; set; } = false;
        [DataType(DataType.Date)] public DateTime? IsPayDate { get; set; }
        public decimal Amount { get; set; }
        public string? TaxAttachment { get; set; }

    }
}
