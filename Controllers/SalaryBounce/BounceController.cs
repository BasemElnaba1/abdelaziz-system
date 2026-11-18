using HossamFullAuth .Services.Employee;
using HossamFullAuth .Services.SalaryBounce;
using HossamFullAuth .ViewModels.SalaryBounce;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Microsoft.AspNetCore.Mvc; 

namespace HossamFullAuth .Controllers.SalaryBounce
{
    // Legacy MVC5 UI is incomplete; keep this module outside the active route surface.
    [NonController]
    [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
    public class BounceController : Controller
    {
        private readonly IBounceManagerService _BounceService;

        public BounceController(IBounceManagerService bounceService)
        {
            _BounceService = bounceService;
        }

        [HttpGet]
        public ActionResult GetAllForEmplyoee(int id)
        {
            return PartialView("_GetAllForEmplyoee", _BounceService.GetAllForEmplyoee(id));
        }

        [HttpGet]
        public ActionResult Create()
        {
            return PartialView("_CreateBounce");
        }

        [HttpPost]
        public ActionResult Create(ViewBounceViewModel model)
        {
            _BounceService.CreateNew(model);
            return RedirectToAction(actionName:"GetAllForEmplyoee",routeValues:new { id = model.EmployeeId });
        }

        [HttpGet]
        public ActionResult Edit(int id)
        {
            return PartialView("_Edit", _BounceService.GetById(id));
        }

        [HttpPost]
        public ActionResult Edit(ViewBounceViewModel model)
        {
            _BounceService.Edit(model);
            return RedirectToAction(actionName: "GetAllForEmplyoee", routeValues: new { id = model.EmployeeId });
        }

        [HttpPost]
        public ActionResult Delete(int id , int empId)
        {
            _BounceService.Delete(id);
            return RedirectToAction(actionName: "GetAllForEmplyoee", routeValues: new { id = empId });
            //return RedirectToAction(actionName: "Details",controllerName: "Employee", routeValues: new { id = empId });
        }

    }
}
