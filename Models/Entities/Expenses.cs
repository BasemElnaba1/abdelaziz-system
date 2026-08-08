using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace HossamFullAuth.Models.Entities
{
    public class Expenses : BaseModel
    {
        public decimal Amount { get; set; }
        public string ReceiptAtt { get; set; }
        [DataType(DataType.Date)]
        public DateTime Date { get; set; }
        [Display(Name ="State")]
        public bool IsDone { get; set; }
        public string ApprovalAtt { get; set; }
        public string Description { get; set; }

        //------------- relation
        [ForeignKey("SupplierContract")]
        public int? SupplierContractId { get; set; }
        public virtual SupplierContract SupplierContract { get; set; }

        [ForeignKey("BankAccounts")]
        public int? BankAccountsId { get; set; }
        public BankAccounts BankAccounts { get; set; }

        [ForeignKey("Request")]
        public int? RequestId { get; set; }
        public virtual Request Request { get; set; }
    }
}
