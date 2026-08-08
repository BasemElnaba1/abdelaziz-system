using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace HossamFullAuth.Models.Entities
{
    public class SupplierServices : BaseModel
    {


        [ForeignKey(nameof(TypeOfService))]
        public int TypeOfServiceId { get; set; }
        public TypeOfService TypeOfService { get; set; }

        [ForeignKey(nameof(Supplier))]
        public int SupplierId { get; set; }
        public virtual Supplier Supplier { get; set; }


    }
}
