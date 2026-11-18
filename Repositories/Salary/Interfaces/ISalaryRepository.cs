using HossamFullAuth.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;

namespace HossamFullAuth.Repositories.Salary.Interfaces
{
using Expenses = HossamFullAuth.Models.Entities.Expenses;
using Salaries = HossamFullAuth.Models.Entities.Salaries;
    public interface ISalaryRepository : IRepository<Models.Entities.Salaries>
    {
        void EditSalaryExpenses(int empId, decimal ammount);

        void DeleteSalaryExpenses(int empId);

        IEnumerable<Models.Entities.Salaries> GetSalariesToPay(DateTime Now, DateTime AddWeak);

        List<Models.Entities.Salaries> GetAllForEmployee(int EmpId);

        List<Models.Entities.Salaries> ClearSalary(int EmpId, DateTime date);

        IEnumerable<Models.Entities.Salaries> RByDate(ViewModels.Expenses.CreateExpensesReportViewModel model);
        IReadOnlyList<decimal> GetClearedAmountsForProject(
            int projectId,
            DateTime fromDate,
            DateTime toDate);
        IReadOnlyList<ViewModels.Expenses.ViewExpensesReportViewModel> GetClearedExpensesForProject(
            ViewModels.Expenses.CreateProjectExpensesReportViewModel model);


    }
}
