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

        //-----------------------------------------------
        [ForeignKey("Supplier")]
        public int SupplierId { get; set; }
        public Supplier Supplier { get; set; }


        [ForeignKey("Project")]
        public int ProjectId { get; set; }
        public Project Project { get; set; }

        public virtual ICollection<Expenses> Expensess { get; set; }

        public SupplierContract()
        {
            Expensess = new HashSet<Expenses>();
        }

    }
}
