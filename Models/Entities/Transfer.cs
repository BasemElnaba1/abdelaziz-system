using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Transfer")]
    public class Transfer:BaseModel
    {
        public decimal Amount { get; set; }
        public bool RequiresBankAccountTransaction { get; set; }
        public string ReferenceNumber { get; set; } = string.Empty;
        public string TransferApprovalAtt { get; set; }
        public string BankStateAtt { get; set; }
        public DateTime? DateOfCollect { get; set; }

    }
}
