using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.ViewModels.Tenant
{
    public class CreateTenantViewModel:ViewTenantViewModel
    {
        [Display(Name = "Passport No Attachment")]
        public IFormFile? PassportNoAtt { get; set; }
        [Display(Name = "ID-No Attachment")]
        public IFormFile? IdNoAtt { get; set; }
        [Display(Name = "License No Attachment")]
        public IFormFile? LicinseNoAtt { get; set; }
        [Display(Name = "Trn No Attachment")]
        public IFormFile? TrnNoAtt { get; set; }
    }
}
