using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.ViewModels.Contract
{
    public class CreateContractViewModel : ViewContractViewModel
    {
        [Display(Name = "Sign Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public IFormFile? SignAttachment { get; set; }
        [Display(Name = "Tawtheeq Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public IFormFile? TawtheeqAttachment { get; set; }
    }
}
