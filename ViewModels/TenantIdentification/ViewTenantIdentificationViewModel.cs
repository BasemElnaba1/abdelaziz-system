using HossamFullAuth.Models.Enums;
using System.ComponentModel.DataAnnotations;
using Type = HossamFullAuth.Models.Enums.Type;

namespace HossamFullAuth.ViewModels.TenantIdentification
{
    public class ViewTenantIdentificationViewModel
    {
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public int TenantId { get; set; }
        //
        [Display(Name = "Tenant Type")]
        public Type Type { get; set; }
        //
        [Display(Name = "Identification")]
        public Identification Identification { get; set; }
        //
        [Display(Name = "Identification Number")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Number { get; set; }
        //
        [Display(Name = "Attachment Document")]
        public string AttachmentDocument { get; set; }
    }
}