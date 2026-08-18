using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.ViewModels.Request;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web;

namespace HossamFullAuth.Services.Expenses
{
    public interface IExpensesManagerServices
    {
        List<ViewExpensesViewModel> GetExpensesForContract(int? id);
        List<ViewExpensesViewModel> GetExpensesForRequest(int? id);
        ExpenseLinesViewModel GetExpenseLines(int? id, string type);
        ExpenseLookupOptions GetReportLookupOptions();
        bool ChangePaymentCount(int? id, string type, int numberOfPayments);
        List<ViewExpensesToCloseViewModel> GetExpensesToPay(DateTime Now, DateTime AddMonths);
        EditExpensesViewModel GetEditViewModel(int? id, string type);
        bool CreateExpensesForContract(int? supplierContractId);
        bool CreateExpensesForRequest(int? request);

        void CreateExpensesForRequest(CreateRequestViewModel request);

        void DeleteAllExpensesForContract(int? id);
        void DeleteAllExpensesForRequest(int? id);

        decimal GetExpencesValueForUnit(CreateProjectExpensesReportViewModel model);


        #region ClearExpenses

        //-----------------Clear Expenses----------
        ClearExpensesViewModel GetExpensesToClear(int id);
        ClearExpensesViewModel ClearExpenses(ClearExpensesViewModel model , string path);
        ClearExpensesWorkflowResult ClearExpensesAndResolveDestination(
            ClearExpensesViewModel model,
            string path);
        ViewExpensesViewModel UnClearExpenses(int id);
        bool UploadAttachment(ClearExpensesViewModel model, string serverPath);
        #endregion



        void EditExpenses(ViewExpensesViewModel expenses, string serverPath);
        void ChangeDeleteSatatforExpensesByContract(int? id);
        void ChangeDeleteSatatforExpensesByRequest(int? id);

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
