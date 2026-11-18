using Microsoft.AspNetCore.Mvc; 

namespace HossamFullAuth .Controllers
{
    [AllowAnonymous]
    public class ErrorController : Controller
    {
        // GET: Error
        [HttpGet]
        public ActionResult Error()
        {
            return View("Error");
        }

        [HttpGet]
        public new ActionResult NotFound()
        {
            return base.NotFound();
        }

        //public ActionResult Get()
        //{
        //    using (var dbContext = new HossamFullAuth DbContext())
        //    {
        //        dbContext.UsersLogs.Add(new UserLog()
        //        {
        //            UserHostAddress = Request.UserHostAddress != "::1" ? Request.UserHostAddress : "127.0.0.1",
        //            UserHostName = Request.UserHostName != "::1" ? Request.UserHostName : "127.0.0.1",
        //            UserAgent = Request.UserAgent,
        //            Id = 0,
        //            UserDetails = Request.LogonUserIdentity != null && Request.LogonUserIdentity.IsAuthenticated
        //                ? Request.LogonUserIdentity.AuthenticationType
        //                : (Request.LogonUserIdentity != null && Request.LogonUserIdentity.IsAnonymous).ToString()
        //        });
        //        dbContext.SaveChanges();
        //    }

        //    return RedirectToAction(actionName: "Index", controllerName: "Home");
        //}
    }
}
