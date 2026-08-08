using HossamFullAuth.Models.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace HossamFullAuth.Models.Entities
{
    public class Request : BaseModel
    {
        //-----------Unique id for email--------------

        public string UniqueColm { get; set; } = $"Req-{DateTime.Now.ToString("yyyyMMddHHmmss")}";
        public string Type { get; set; }
        public string Description { get; set; }
        public DateTime Date { get; set; }
        public int NOOfPayment { get; set; }
        public decimal Amount { get; set; }

        public StateOfRequest State { get; set; }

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
        public int SupplierId { get; set; }
        public virtual Supplier Supplier { get; set; }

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
