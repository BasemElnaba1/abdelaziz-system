using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.ViewModels.Request;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HossamFullAuth.Services.Expenses
{
    public interface IExpensesManagerServices
    {
        List<ViewExpensesViewModel> GetExpensesForContract(int? id);
        List<ViewExpensesViewModel> GetExpensesForRequest(int? id);
        ExpenseLinesViewModel GetExpenseLines(int? id, string type);
        ExpenseLookupOptions GetReportLookupOptions();
        ExpenseScheduleOperationResult ChangePaymentCount(
            int? id,
            ExpenseSourceType sourceType,
            int numberOfPayments);
        List<ViewExpensesToCloseViewModel> GetExpensesToPay(DateTime Now, DateTime AddMonths);
        EditExpensesViewModel GetEditViewModel(int? id, string type);
        bool CreateExpensesForContract(int? supplierContractId);
        bool CreateExpensesForRequest(int? request);

        void CreateExpensesForRequest(CreateRequestViewModel request);

        decimal GetExpencesValueForUnit(CreateProjectExpensesReportViewModel model);


        ClearExpensesViewModel GetExpensesToClear(int id);
        ViewExpensesViewModel get(int id);
        List<ExpensesExelViewModel> ChangeToExpensesExelViewMOdel(List<ViewExpensesReportViewModel> ExpesnsesReportVM);
        List<ViewExpensesReportViewModel> RBySupplier(ViewModels.Expenses.CreateExpensesReportViewModel model);
        ExpensesReportResult BuildExpensesReport(CreateExpensesReportViewModel model);

        decimal UnitShareFromProjectExp(CreateExpensesReportViewModel model);

        List<ViewProjectExpensesReportViewModel> ProjectExpensesReport(CreateProjectExpensesReportViewModel model);

        List<ViewSupplierExpensesReportViewModel> SupplierExpensesReport(CreateSupplierExpensesReportViewModel model);

        List<ViewDebtsReportViewModel> DebitsReport(CreateDebitsReportViewModel model);
        DebitsReportResult BuildDebitsReport(CreateDebitsReportViewModel model);
    }
}
