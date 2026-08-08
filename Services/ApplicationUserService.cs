using System.Security.Claims;
using HossamFullAuth.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace HossamFullAuth.Services.Services
{
    public static class ApplicationUserService
    {
        private static IHttpContextAccessor _httpContextAccessor;
        private static UserManager<Users> _userManager;

        public static void Initialize(IHttpContextAccessor httpContextAccessor, UserManager<Users> userManager)
        {
            _httpContextAccessor = httpContextAccessor;
            _userManager = userManager;
        }

        public static Users GetUser()
        {
            var id = _httpContextAccessor?.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }
            return _userManager?.FindByIdAsync(id).GetAwaiter().GetResult();
        }
    }
}
