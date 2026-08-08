using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Tenant
{
    public class DeleteTenantViewModel
    {
        [Required]
        public int Id { get; set; }
    }
}