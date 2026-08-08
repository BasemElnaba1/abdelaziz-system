using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Owner
{
    public class DeleteOwnerViewModel
    {
        [Required]
        public int Id { get; set; }
    }
}