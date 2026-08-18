using System;
using HossamFullAuth.ViewModels.Contract;
using System.ComponentModel.DataAnnotations;
using System.Web;

namespace HossamFullAuth.ViewModels.CaseContract
{
    public class ViewCaseContractViewModel
    {
        public int Id { get; set; }
        
        [Display(Name = "Date")]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime Date { get; set; }
        //
        [Display(Name = "Contract Casing Form Attachment")]
        public string ContractCasingForm { get; set; }
        [Display(Name = "Contract Casing Form Attachment")]
        public HttpPostedFileBase ContractCasingFormAtt { get; set; }
        //
        public int ContractId { get; set; }
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public ViewContractViewModel? Contract { get; set; }
    }
}
