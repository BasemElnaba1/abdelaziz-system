using System.ComponentModel.DataAnnotations;
using System.Web;

namespace HossamFullAuth.ViewModels.Tenant
{
    public class CreateTenantViewModel:ViewTenantViewModel
    {
        [Display(Name = "Passport No Attachment")]
        public HttpPostedFileBase? PassportNoAtt { get; set; }
        [Display(Name = "ID-No Attachment")]
        public HttpPostedFileBase? IdNoAtt { get; set; }
        [Display(Name = "License No Attachment")]
        public HttpPostedFileBase? LicinseNoAtt { get; set; }
        [Display(Name = "Trn No Attachment")]
        public HttpPostedFileBase? TrnNoAtt { get; set; }
    }
}
