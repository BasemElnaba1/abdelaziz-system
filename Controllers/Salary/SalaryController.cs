using HossamFullAuth .Services.Salary;
using HossamFullAuth .Services.SalaryBounce;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Microsoft.AspNetCore.Mvc; 

namespace HossamFullAuth .Controllers.Salary
{
    public class SalaryController : Controller
    {
        private readonly ISalaryManagerService _SalaryManagerService;

        public SalaryController(ISalaryManagerService salaryManagerService)
        {
            _SalaryManagerService = salaryManagerService;
        }

        public ActionResult ClearSalary(int EmpId , DateTime date)
        {
            _SalaryManagerService.ClearAndScheduleNextSalary(EmpId, date);

            //_BounceService.ClearBounces(salary.EmployeeId , salary.Date);

            return RedirectToAction(controllerName: "Home" , actionName : "SalariesToPay");
        }

        public ActionResult GetAllSalariesForEmployee(int EmpId)
        {
            return PartialView("_GetAllSalariesForEmployee",_SalaryManagerService.GetAllForEmployee(EmpId));
        }

    }
}
