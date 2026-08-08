using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels
{
    public class VerifyEmailViewModel
    {
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress]

        public string Email { get; set; }
    }
}
