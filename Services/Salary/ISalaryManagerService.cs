using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Employee;
using HossamFullAuth.ViewModels.Salary;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace HossamFullAuth.Services.Salary
{
    public interface ISalaryManagerService
    {
        void CreateSalaryExpenses(ViewEmployeeViewModel model , List<CreateSalariesViewModel> accounts);
        void CreateSalaryExpensesAfterPay(List<Models.Entities.Salaries> model);
        void EditSalaryExpenses(int empId, decimal ammount);

        void DeleteSalaryExpenses(int empId);

        List<ViewSalariesViewModel> GetAllForEmployee(int EmpId);
        List<Models.Entities.Salaries> ClearSalary(int EmpId , DateTime date);
        bool ClearAndScheduleNextSalary(int employeeId, DateTime date);

        List<ViewSalariesToPayViewModel> GetSalariesToPay(DateTime Now, DateTime AddWeak);

    }
}
