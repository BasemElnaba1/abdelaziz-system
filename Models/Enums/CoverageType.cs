using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.Models.Enums;
public enum CoverageType
{
    [Display(Name = "Covered by Contract")] IncludedInContract,
    [Display(Name = "Company Pays / Extra Expense")] OwnerExtraCharge,
    [Display(Name = "Tenant Pays")] TenantPaid
}
