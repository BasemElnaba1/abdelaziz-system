using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Unit
{
    public class DeleteUnitViewModel
    {
        [Required]
        public int Id { get; set; }
    }
}