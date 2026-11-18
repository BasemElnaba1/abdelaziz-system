using Microsoft.AspNetCore.Identity;

namespace HossamFullAuth.Models
{
    public class Users : IdentityUser
    {
        public bool IsSupplierAccount { get; set; }
        public string FullName { get; set; }
        public DateTime PortalAccessRequestedAt { get; set; } = DateTime.UtcNow;
    }
}
