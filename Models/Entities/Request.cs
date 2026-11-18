using HossamFullAuth.Models.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace HossamFullAuth.Models.Entities
{
    public class Request : BaseModel, IConcurrencyTracked
    {
        //-----------Unique id for email--------------

        public string UniqueColm { get; set; } = $"Req-{DateTime.Now.ToString("yyyyMMddHHmmss")}";
        public List<RequestGood> RequiredGoods { get; set; } = [];
        public RequestPriority Priority { get; set; }
        public DateTime? SupplierAssignedAt { get; set; }
        public DateTime? SupplierViewedAt { get; set; }
        public string? QuotationAttachmentKey { get; set; }
        public string Type { get; set; }
        public string Description { get; set; }
        public DateTime Date { get; set; }
        public int NOOfPayment { get; set; }
        public decimal Amount { get; set; }

        // Historical context captured by the request, never inferred from a later tenancy.
        public int? TenantId { get; set; }
        public Tenant? Tenant { get; set; }
        public int? AssignedSupplierContractId { get; set; }
        public SupplierContract? AssignedSupplierContract { get; set; }

        // Null coverage identifies historical workflows; routing never rewrites them.
        public int? ContractId { get; set; }
        public Contract? Contract { get; set; }
        public CoverageType? CoverageType { get; set; }
        public decimal? QuotationAmount { get; set; }
        public string? QuotationDescription { get; set; }
        public string? CostApprovedBy { get; set; }
        public DateTime? CostApprovedAt { get; set; }
        public string? InternalNotes { get; set; }
        public Guid Version { get; set; } = Guid.NewGuid();
        public DateTime? PendingVerificationAt { get; set; }
        public string? VerifiedByEmployeeId { get; set; }
        public DateTime? VerifiedAt { get; set; }
        public StateOfRequest State { get; set; }
        public DateTime? CompletedDate { get; set; }
        public DateTime? SupplierReviewedAt { get; set; }
        public DateTime? WorkStartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }

        //relation//

        [ForeignKey("Project")]
        public int? ProjectId { get; set; }
        public virtual Project Project { get; set; }

        //---------------------
        [ForeignKey("Unit")]

        public int? UnitId { get; set; }
        public virtual Unit Unit { get; set; }

        //--------------------
        [ForeignKey("Supplier")]
        public int? SupplierId { get; set; }
        public virtual Supplier? Supplier { get; set; }

        // Private storage key managed by IFileStorageService. Attachments are
        // served only through authorized controller actions.
        public string? AttachmentKey { get; set; }
        public List<string> PhotoKeys { get; set; } = [];

        public string? RejectionReason { get; set; }

        //--------------------
        [ForeignKey("TypeOfService")]
        public int TypeOfServiceId { get; set; }
        public TypeOfService TypeOfService { get; set; }

        //-------------------
        public virtual ICollection<Expenses> Expensess { get; set; }

        public Request()
        {
            Expensess = new HashSet<Expenses>();
        }
    }
}
