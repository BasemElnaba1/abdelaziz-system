using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("ChequeWithOutDate")]
    public class ChequeWithOutDate:BaseModel
    {
        public decimal Amount { get; set; }
        [DataType(DataType.Date)]
        public DateTime? DateInsideAccount { get; set; }
    }
}