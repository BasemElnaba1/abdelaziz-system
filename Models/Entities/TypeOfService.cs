using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace HossamFullAuth.Models.Entities
{
    public class TypeOfService : BaseModel
    {
        public string Name { get; set; }
        public bool IsUrgent { get; set; }

        public ICollection<SupplierServices> SupplierServices { get; set; }

        public TypeOfService()
        {
            SupplierServices = new HashSet<SupplierServices>();

        }
        //relation-------------------

        //public virtual ICollection<Supplier> Suppliers { get; set; }

        //public TypeOfService()
        //{
        //    Suppliers = new HashSet<Supplier>();
        //}
    }
}
