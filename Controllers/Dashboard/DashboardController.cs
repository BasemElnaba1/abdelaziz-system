using Microsoft.AspNetCore.Mvc; 

namespace HossamFullAuth .Controllers.Dashboard
{
    [Authorize]
    public class DashboardController : Controller
    {
        public ActionResult Index()
        {
            return View();
        }
    }
}