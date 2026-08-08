using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.User
{
    public class ApplicationUserViewModel
    {
        public string Id { get; set; }
        [Display(Name = "UserName")]
        public string UserName { get; set; }
        [Display(Name = "Email")]
        public string Mail { get; set; }
        [Display(Name = "Locked")]
        public bool IsLocked { get; set; }
    }
}