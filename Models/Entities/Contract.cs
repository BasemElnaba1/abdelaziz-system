using HossamFullAuth.Models.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Contract")]
    public class Contract : BaseModel, IConcurrencyTracked
    {
        public Guid Version { get; set; } = Guid.NewGuid();
        [DataType(DataType.Date)] public DateTime CreateContractDate { get; set; }
        [DataType(DataType.Date)] public DateTime StartDate { get; set; }

        [DataType(DataType.Date)] public DateTime EndDate { get; set; }
        public string Notes { get; set; }
        //-----------------
        [ForeignKey("Unit")] public int UnitId { get; set; }

        public Unit Unit { get; set; }

        //------------------
        [ForeignKey("Tenant")] public int TenantId { get; set; }
        public Tenant Tenant { get; set; }
        public decimal ContractAmount { get; set; }
        public string TawtheeqNo { get; set; }
        public int NoOfPayments { get; set; }

        public TypeOfPayment TypeOfPayment { get; set; }
        public HossamFullAuthTaxes HossamFullAuthTaxes { get; set; }

        ////---------------
        [ForeignKey("Deposit")] public int DepositId { get; set; }
        public Deposit Deposit { get; set; }
        public ContractState ContractState { get; set; }
        public ICollection<Payment> Payments { get; set; }

        public string SignAtt { get; set; }
        public string TawtheeqAtt { get; set; }
        public bool IsSend { get; set; } = false;
        public DateTime? SendDate { get; set; }

        public string InvoiceNo { get; set; }

        [DataType(DataType.Date)]
        public DateTime? ActualTerminationDate { get; set; }

        [StringLength(1000)]
        public string TerminationReason { get; set; } = string.Empty;

        public ICollection<LegalCase> LegalCases { get; set; } = new HashSet<LegalCase>();

        public Contract()
        {
            Payments = new HashSet<Payment>();
        }
    }
}
