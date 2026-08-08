using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Project
{
    public class DeleteProjectViewModel
    {
        [Required]
        public int Id { get; set; }
    }
}