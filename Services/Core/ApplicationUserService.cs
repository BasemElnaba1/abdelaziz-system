using System.Security.Claims;
using HossamFullAuth.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Services.Core
{
    public static class ApplicationUserService
    {
        private static IServiceProvider _services;

        public static void Initialize(IServiceProvider services)
        {
            _services = services;
        }

        public static Users GetUser()
        {
            if (_services == null)
            {
                return null;
            }

            var httpContextAccessor = _services.GetRequiredService<IHttpContextAccessor>();
            var id = httpContextAccessor?.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            // UserManager<T> is scoped (and carries a scoped DbContext); resolve it from a
            // fresh scope per call instead of caching one for the app lifetime.
            using (var scope = _services.CreateScope())
            {
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();
                return userManager.FindByIdAsync(id).GetAwaiter().GetResult();
            }
        }

        public static void LogException(Exception exception)
        {
            if (_services == null) return;
            using var scope = _services.CreateScope();
            scope.ServiceProvider
                .GetRequiredService<ApplicationLog.IApplicationLogManagerService>()
                .Insert(exception);
        }
    }
}
