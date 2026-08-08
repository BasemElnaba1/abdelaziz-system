using HossamFullAuth.ViewModels.SupplierContractViewModel;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Supplier
{
    public class ViewSupplierViewModel
    {
        public int Id { get; set; }
        [Required]
        [Display(Name = "Supplier")]
        public string Name { get; set; }
        //public string Service { get; set; }
        [Required]
        public string AccNO { get; set; }
        [Required]
        public string PhoneNumber { get; set; }
        public string PhoneNumber2 { get; set; }
        [EmailAddress]
        [Required]
        public string Email { get; set; }

        public string Address { get; set; }
        [Display(Name ="Bank Name")]
        [Required]
        public string BankName { get; set; }
        [Display(Name = "Services")]
        [Required]
        public int TypeOfServiceId { get; set; }
        //relation//
        //public int SupplierContractId { get; set; }

        public ICollection<ViewModels.SupplierService.ViewSupplierServiceViewModel> SupplierServices { get; set; }
        public ICollection<ViewSupplierContractViewModel> SupplierContracts { get; set; }

        public ViewSupplierViewModel()
        {
            SupplierContracts = new HashSet<ViewSupplierContractViewModel>();
            SupplierServices = new HashSet<SupplierService.ViewSupplierServiceViewModel>();
        }
    }
}