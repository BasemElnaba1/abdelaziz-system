using HossamFullAuth.Security;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Maintenance
{
    // Placeholder-only module; expose it after the maintenance workflow exists.
    [NonController]
    [Authorize]
    public class MaintenanceController : Controller
    {
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
            return View();
        }
    }
}
