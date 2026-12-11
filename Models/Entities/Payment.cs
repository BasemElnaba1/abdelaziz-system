using HossamFullAuth.Models.Enums;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Payment")]
    public class Payment : BaseModel, IConcurrencyTracked
    {
        public string ScheduledChequeBankName { get; set; } = string.Empty;
        public string ScheduledChequeNumber { get; set; } = string.Empty;
        public string ScheduledTransferReference { get; set; } = string.Empty;
        public Guid Version { get; set; } = Guid.NewGuid();
        public PaymentWorkflowGeneration? WorkflowGeneration { get; set; }
        // Immutable economic/due period. Payment.Date remains the operational
        // schedule/collection date used by legacy workflows and must not be used
        // to infer these values for previously settled records.
        public DateTime? ObligationPeriodStart { get; set; }
        public DateTime? ObligationPeriodEnd { get; set; }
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

        [ForeignKey(nameof(TargetAccount))]
        public int? TargetAccountId { get; set; }
        public BankAccounts? TargetAccount { get; set; }

        [ForeignKey(nameof(LegalCase))]
        public int? LegalCaseId { get; set; }
        public LegalCase? LegalCase { get; set; }

        [ForeignKey(nameof(ParentPayment))]
        public int? ParentPaymentId { get; set; }
        public Payment? ParentPayment { get; set; }

        public DateTime? VoidedAt { get; set; }

        [StringLength(1000)]
        public string VoidReason { get; set; } = string.Empty;
        //[ForeignKey("Bill")]
        //public int BillId { get; set; }
        //public Bill Bill { get; set; }
    }
}
