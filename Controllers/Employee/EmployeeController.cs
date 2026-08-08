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
    public class EmployeeController : Controller
    {
        private readonly IEmployeeManagerService _EmployeeService;
        private readonly ISalaryManagerService _SalaryService;


        public EmployeeController()
        {
            _EmployeeService = new EmployeeManagerService();
            _SalaryService = new SalaryManagerService();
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

            var newEmp = _EmployeeService.CreateNew(model);
            _SalaryService.CreateSalaryExpenses(newEmp,model.Accounts);
            return RedirectToAction("GetAll");
        }

        [HttpGet]
        public ActionResult Delete(int id)
        {
            _EmployeeService.Delete(id);
            _SalaryService.DeleteSalaryExpenses(id);
            return RedirectToAction("index");
        }

        [HttpGet]
        public ActionResult Edit(int id)
        {
            return PartialView("_Edit", _EmployeeService.GetById(id));
        }

        [HttpPost]
        public ActionResult Edit(ViewEmployeeViewModel employee)
        {
            _EmployeeService.Edit(employee);
            _SalaryService.EditSalaryExpenses(employee.Id , employee.Salary);
            return RedirectToAction("GetAll");
        }

        [HttpGet]
        public ActionResult Details(int id)
        {
            return View(_EmployeeService.GetById(id));
        }
    }
}