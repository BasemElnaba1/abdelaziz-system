using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Supplier
{
    public class EditSupplierViewModel
    {
        public int Id { get; set; }
        [Required]
        public string Name { get; set; }
        [Required]
        [Display(Name = "Type Of Service")]
        public int TypeOfServiceId { get; set; }
        [Display(Name ="Bank Name")]
        public string BankName { get; set; }
        public string AccNO { get; set; }
        public string PhoneNumber { get; set; }
        public string PhoneNumber2 { get; set; }
        public string Email { get; set; }
        public string Address { get; set; }

        public ICollection<ViewModels.SupplierService.ViewSupplierServiceViewModel> SupplierServices { get; set; }

        public EditSupplierViewModel()
        {
            SupplierServices = new HashSet<SupplierService.ViewSupplierServiceViewModel>();

        }

    }
}