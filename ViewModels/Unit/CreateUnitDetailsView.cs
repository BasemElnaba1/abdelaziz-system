using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Project;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Unit
{
    public class CreateUnitDetailsView
    {
        [Display(Name = "Type Of Unit")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public TypeOfUnit TypeOfUnit { get; set; }
        [Display(Name = "Project")]
        public int ProjectId { get; set; }

        public IEnumerable<ViewProjectViewModel> Projects { get; set; }

        public CreateUnitDetailsView()
        {
            Projects = new List<ViewProjectViewModel>();
        }
    }
}
