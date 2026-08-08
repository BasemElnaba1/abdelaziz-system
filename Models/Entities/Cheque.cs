using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Cheque")]
    public class Cheque : BaseModel
    {
        public string BankName { get; set; }
        public string ChequeNo { get; set; }
        [DataType(DataType.Date)]
        public DateTime ReceivedDate { get; set; }
        [DataType(DataType.Date)]
        public DateTime? DateInsideAccount { get; set; }
        [DataType(DataType.Date)]
        public DateTime? DateOfCollect { get; set; }
        public decimal Amount { get; set; }
        public string CopyAtt { get; set; }
        public string DateOfCollectAtt { get; set; }
        public string BankStateAtt { get; set; }
    }
}