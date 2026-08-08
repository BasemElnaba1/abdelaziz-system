using System.Diagnostics;
using HossamFullAuth.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;

        public HomeController(ILogger<HomeController> logger)
        {
            _logger = logger;
        }

        [Authorize]
        public IActionResult Index()
        {
            return View();
        }

        [Authorize]

        public IActionResult Privacy()
        {
            return View();
        }

        [Authorize(Policy = global::HossamFullAuth.Security.AuthorizationPolicies.AdministratorsOnly)]
        public IActionResult Admin()
        {
            return View();
        }

        [Authorize(Roles = global::HossamFullAuth.Security.ApplicationRoles.User)]
        public IActionResult User()
        {
            return View();
        }


        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
