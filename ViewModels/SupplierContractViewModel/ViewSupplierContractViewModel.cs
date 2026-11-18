using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.Supplier;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.SupplierContractViewModel
{
    public class ViewSupplierContractViewModel
    {
        public int? SupplierContractId { get; set; }
        [Required]
        [DataType(DataType.Date)]
        public HossamFullAuth.Models.Enums.CoverageType CoverageType { get; set; }
        public DateTime StartDate { get; set; }
        [Required]
        [DataType(DataType.Date)]
        public DateTime EndDate { get; set; }
        [Required]
        public decimal Amount { get; set; }
        [Required]
        public int NOOfPayment { get; set; }
        [Required]
        public string CopyAtt { get; set; }
        public string State { get {
                if (IsClosed)
                {
                    return "closed";
                }
                else
                {
                    return "open";
                }
            } }
        public bool IsClosed { get; set; }
        public int SupplierId { get; set; }
        [Required]
        [Display(Name ="Project")]
        public int ProjectId { get; set; }
        public ViewProjectViewModel Project { get; set; }
        public ViewSupplierViewModel Supplier { get; set; }
        public ICollection<Models.Entities.Expenses> Expenses { get; set; }

        [Display(Name = "Contract Attachment")]
        public HttpPostedFileBase CreateCopyAtt { get; set; }

        public ViewSupplierContractViewModel()
        {
            Expenses = new HashSet<Models.Entities.Expenses>();
        }
    }
}