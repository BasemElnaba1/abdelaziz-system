using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace HossamFullAuth.Models.Entities
{
    public class Expenses : BaseModel, IConcurrencyTracked
    {
        public Guid Version { get; set; } = Guid.NewGuid();
        public decimal Amount { get; set; }
        [DataType(DataType.Date)]
        public DateTime? DueDate { get; set; }
        [MaxLength(200)] public string? BankName { get; set; }
        [MaxLength(100)] public string? BankAccountNumber { get; set; }
        [MaxLength(100)] public string? ChequeNumber { get; set; }
        public string ReceiptAtt { get; set; }
        [DataType(DataType.Date)]
        public DateTime Date { get; set; }
        [Display(Name ="State")]
        public bool IsDone { get; set; }
        public bool RequiresBankAccountTransaction { get; set; }
        public string ApprovalAtt { get; set; }
        public string Description { get; set; }
        [System.ComponentModel.DataAnnotations.MaxLength(2000)]
        public string? Notes { get; set; }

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
