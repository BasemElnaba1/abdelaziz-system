using HossamFullAuth .Services.Employee;
using HossamFullAuth .Services.Salary;
using HossamFullAuth .ViewModels.Employee;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Microsoft.AspNetCore.Mvc; 

namespace HossamFullAuth .Controllers.Employee
{
    // Legacy MVC5 UI is incomplete; keep this module outside the active route surface.
    [NonController]
    [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
    public class EmployeeController : Controller
    {
        private readonly IEmployeeManagerService _EmployeeService;
        public EmployeeController(IEmployeeManagerService employeeService)
        {
            _EmployeeService = employeeService;
        }

        // GET: Employee
        public ActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public ActionResult GetAll()
        {

            return PartialView("_GetAll", _EmployeeService.GetAllEmployees());
        }

        [HttpGet]
        public ActionResult Create()
        {
            return PartialView("_CreateEmployee");
        }

        [HttpPost]
        public ActionResult Create(CreateEmployeeViewModel model)
        {

            _EmployeeService.CreateWithSalary(model);
            return RedirectToAction("GetAll");
        }

        [HttpPost]
        public ActionResult Delete(int id)
        {
            _EmployeeService.DeleteWithSalary(id);
            return RedirectToAction("index");
        }

        [HttpGet]
        public ActionResult Edit(int id)
        {
            var employee = _EmployeeService.GetById(id);
            return employee == null ? NotFound() : PartialView("_Edit", employee);
        }

        [HttpPost]
        public ActionResult Edit(ViewEmployeeViewModel employee)
        {
            _EmployeeService.EditWithSalary(employee);
            return RedirectToAction("GetAll");
        }

        [HttpGet]
        public ActionResult Details(int id)
        {
            var employee = _EmployeeService.GetById(id);
            return employee == null ? NotFound() : View(employee);
        }
    }
}
