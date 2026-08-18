using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Project;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.Validations;

namespace HossamFullAuth.ViewModels.Unit
{
    public class ViewUnitViewModel
    {
        public int Id { get; set; }
        //
        [Display(Name = "Unit Name")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Name { get; set; }
        //
        [Display(Name = "Number Of Rooms")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public int NumberOfRooms { get; set; }
        //
        [Display(Name = "Municipality No")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string TawtheeqNo { get; set; }
        //
        [Display(Name = "Premise No")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string PremiseNo { get; set; }
        //
        [Display(Name = "Floor No")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Floor(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "FloorValidation")]
        public string FloorNo { get; set; }
        //
        [Display(Name = "State Unit")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public UnitState State { get; set; }

        [Display(Name = "State Unit")]
        public string UnitState
        {
            get { return State.ToString(); }
        }

        //
        [Display(Name = "Type Of Unit")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public TypeOfUnit TypeOfUnit { get; set; }
        [Display(Name = "Type Of Unit")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string UnitType {
            get { return TypeOfUnit.ToString(); } }
        //
        [Display(Name = "Project")] public int ProjectId { get; set; } 
        //
        [Display(Name = "Project")]
        public ViewProjectViewModel? Project { get; set; }

    }
}
