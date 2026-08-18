using System.ComponentModel.DataAnnotations;
using System.Web;

namespace HossamFullAuth.ViewModels.Contract
{
    public class CreateContractViewModel : ViewContractViewModel
    {
        [Display(Name = "Sign Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public HttpPostedFileBase? SignAttachment { get; set; }
        [Display(Name = "Tawtheeq Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public HttpPostedFileBase? TawtheeqAttachment { get; set; }
    }
}
