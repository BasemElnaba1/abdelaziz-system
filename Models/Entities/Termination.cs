using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Termination")]
    public class Termination : BaseModel
    {
        public string TawtheeqAtt { get; set; }
        public string LetterAtt { get; set; }
        public string AddcAtt { get; set; }
        public string PaymentApprovalAtt { get; set; }
        public string TerminationDetails { get; set; }
        public DateTime Date { get; set; }

        [ForeignKey("Contract")]
        public int ContractId { get; set; }
        public Contract Contract { get; set; }
        public ICollection<Refunds> Refunds { get; set; }

        public Termination()
        {
            Refunds = new HashSet<Refunds>();
        }
    }
}
