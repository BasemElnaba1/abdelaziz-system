using HossamFullAuth.Security;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Maintenance
{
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
