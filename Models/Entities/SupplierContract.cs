using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace HossamFullAuth.Models.Entities
{
    public class SupplierContract : BaseModel
    {
        //[Key]
        //[Column(Order = 0)]
        //[DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        //public int SupplierContractId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public decimal Amount { get; set; }
        public int NOOfPayment { get; set; }
        public string CopyAtt { get; set; }
        public bool IsClosed { get; set; }
        public HossamFullAuth.Models.Enums.CoverageType CoverageType { get; set; } = HossamFullAuth.Models.Enums.CoverageType.OwnerExtraCharge;

        //-----------------------------------------------
        [ForeignKey("Supplier")]
        public int SupplierId { get; set; }
        public Supplier Supplier { get; set; }


        [ForeignKey("Project")]
        public int ProjectId { get; set; }
        public Project Project { get; set; }

        public ICollection<SupplierContractService> Services { get; set; } = new List<SupplierContractService>();

        // Retained for compatibility with historical single-service contracts.
        [ForeignKey(nameof(TypeOfService))]
        public int? TypeOfServiceId { get; set; }
        public TypeOfService? TypeOfService { get; set; }

        // Null means the contract applies to the whole property.
        [ForeignKey(nameof(Unit))]
        public int? UnitId { get; set; }
        public Unit? Unit { get; set; }

        public virtual ICollection<Expenses> Expensess { get; set; }

        public SupplierContract()
        {
            Expensess = new HashSet<Expenses>();
        }

    }
}
