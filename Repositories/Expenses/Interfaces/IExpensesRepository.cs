using HossamFullAuth.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HossamFullAuth.Repositories.Expenses.Interfaces
{
using Expenses = HossamFullAuth.Models.Entities.Expenses;
    public interface IExpensesRepository : IRepository<Models.Entities.Expenses>
    {
        IEnumerable<Models.Entities.Expenses> GetExpensesForContract(int? id);
        IEnumerable<Models.Entities.Expenses> GetExpensesForRequest(int? id);
        IEnumerable<Models.Entities.Expenses> GetExpensesToPay(DateTime Now, DateTime AddMonths);

        void DeleteAllExpensesForContract(int? id);
        void DeleteAllExpensesForRequest(int? id);

        #region ClearExpenses
        //----------------Clear Expenses-------------------------
        Models.Entities.Expenses ClearExpenses(int expensesId , int bankAccountId);
        Models.Entities.Expenses GetExpensesToClear(int id);
        Models.Entities.Expenses UnClearExpenses(int id);
        #endregion

        void ChangeDeleteSatatforExpensesByContract(int? id);
        void ChangeDeleteSatatforExpensesByRequest(int? id);

        IEnumerable<Models.Entities.Expenses> RBySupplier(ViewModels.Expenses.CreateExpensesReportViewModel model);

        IEnumerable<Models.Entities.Expenses> GetContractExpensesForProject(ViewModels.Expenses.CreateProjectExpensesReportViewModel model);
        
        IEnumerable<Models.Entities.Expenses> GetRequestExpensesForProject(ViewModels.Expenses.CreateProjectExpensesReportViewModel model);

        IEnumerable<Models.Entities.Expenses> GetExpensesForUnit(ViewModels.Expenses.CreateProjectExpensesReportViewModel model);
        IEnumerable<Models.Entities.Expenses> GetRefundMoneyExpensesForUnit(ViewModels.Expenses.CreateProjectExpensesReportViewModel model);
        IEnumerable<Models.Entities.Expenses> GetExpensesWithoutRefundMoneyForUnit(ViewModels.Expenses.CreateProjectExpensesReportViewModel model);


        IEnumerable<Models.Entities.Expenses> GetExpensesForSupplier(ViewModels.Expenses.CreateSupplierExpensesReportViewModel model);

        IEnumerable<Models.Entities.Expenses> DebitsReport(ViewModels.Expenses.CreateDebitsReportViewModel model);
    }
}
