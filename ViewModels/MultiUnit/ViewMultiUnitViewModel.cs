using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Unit;

namespace HossamFullAuth.ViewModels.MultiUnit
{
    public class ViewMultiUnitViewModel
    {
        public int Id { get; set; }

        //
        //
        [Display(Name = "Unit")] public int UnitId { get; set; }

        //
        [Display(Name = "Unit")] public ViewUnitViewModel Unit { get; set; }

        //
        [Display(Name = "Contract")] public int ContractId { get; set; }

        //
        [Display(Name = "Contract")] public ViewContractViewModel Contract { get; set; }

    }
}