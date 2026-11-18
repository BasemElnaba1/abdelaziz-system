using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace HossamFullAuth.Models.Entities
{
    public class Supplier : BaseModel
    {
        public string? ApplicationUserId { get; set; }
        public Users? ApplicationUser { get; set; }
        public string Name { get; set; }
        public string AccNO { get; set; }
        public string PhoneNumber { get; set; }
        public string PhoneNumber2 { get; set; }
        public string Email { get; set; }
        public string Address { get; set; }
        public string BankName { get; set; }

        ////relation//

        //[ForeignKey(nameof(TypeOfService))]
        //public int TypeOfServiceId { get; set; }
        //public virtual TypeOfService TypeOfService { get; set; }

        //----------------------------
        public virtual ICollection<SupplierServices> SupplierServices { get; set; }
        public virtual ICollection<SupplierContract> SupplierContracts { get; set; }

        public Supplier()
        {
            SupplierContracts = new HashSet<SupplierContract>();
            SupplierServices = new HashSet<SupplierServices>();
        }

    }
}
