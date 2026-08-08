using Microsoft.AspNetCore.Identity;

namespace HossamFullAuth.Models
{
    public class Users : IdentityUser
    {
        public string FullName { get; set; }
    }
}
