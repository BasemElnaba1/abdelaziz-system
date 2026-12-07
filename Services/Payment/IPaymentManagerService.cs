using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Deposit;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.Unit;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web;

namespace HossamFullAuth.Services.Payment
{
    public interface IPaymentManagerService
    {
        bool CreateNew(CreatePaymentViewModel newDairy);
        List<ViewPaymentViewModel> GetAllPayments();
        ViewPaymentViewModel Get(int id);
        ViewContractViewModel GetContract(int id);
        void Edit(EditPaymentViewModel payment);
        void ContractPayments(ICollection<ViewPaymentViewModel> viewPaymentViewModels, ICollection<Models.Entities.Payment> paymentModels);
        bool Delete(int id);
        IEnumerable<ViewProjectViewModel> GetAllProjects();
        ViewProjectViewModel GetProject(int id);
        IEnumerable<ViewUnitViewModel> GetAllOccupiesUnit(int id);
        IEnumerable<CustomizeViewContractViewModel> Search(int project, int unit, DateTime form, DateTime to);
        void Terminate(int contractId);
        void EditPayments(EditContractViewModel contract,string serverPath);
        int ChangeToBouncePayment(int paymnetId);
        ViewPaymentViewModel GetBill(int id);
        PaymentOperationResult EditPayment(EditPaymentViewModel bill);
        ViewDepositViewModel GetDeposit(int id);
        int EditDeposit(EditDepositViewModel deposit);
        List<CustomizeViewPaymentViewModel> GetAllPendingAndBouncePaymnets();
        ViewPaymentViewModel GetPaymnetIncludeAll(int id);
        IEnumerable<CustomizeViewContractViewModel> GetAllPaymentsIncludeAllDetails();
        void AddAttachment(int id, HttpPostedFileBase attachment, string mapPath);
        List<CustomizeViewPaymentViewModel> GetAllPaymentsInDate(int month, int nowMonth,int ProjectId);
        IEnumerable<CustomizeViewPaymentViewModel> GetInRange(int id, DateTime @from, DateTime to);
        IEnumerable<CustomizeViewPaymentViewModel> GetAllPaymentsInFullDate(DateTime startDate, DateTime endDate, int projectId);
        IEnumerable<Models.Entities.Expenses> GetAllExpenses(DateTime startDate, DateTime endDate, int unitId);
        IEnumerable<ViewContractViewModel> GetLastTwoContract(int itemUnitId);
        void AddAttac(ViewPaymentViewModel payment, string mapPath);
        void EditNotes(EditContractNotesViewModel model);
        void EditPaymentNotes(EditPaymentNotesViewModel model);
        IEnumerable<CustomizeViewPaymentViewModel> GetAllPendingToToday();
        IReadOnlyList<CustomizeViewPaymentViewModel> GetPaymentIndex();
        Task<PaymentIndexViewModel> GetPaymentIndexPageAsync(
            DateTime asOfDate,
            CancellationToken cancellationToken = default);
        Task<IReadOnlyList<CustomizeViewPaymentViewModel>> GetOutstandingPaymentsAsync(
            int? contractId,
            CancellationToken cancellationToken = default);
        Task<ViewPaymentViewModel?> GetPayablePaymentAsync(
            int id,
            CancellationToken cancellationToken = default,
            bool allowChequeSwitch = false);
        Task<ViewContractViewModel?> GetContractPageAsync(
            int id,
            DateTime asOfDate,
            CancellationToken cancellationToken = default);
        Task<ViewPaymentViewModel?> GetPaymentDetailsAsync(
            int id,
            DateTime asOfDate,
            CancellationToken cancellationToken = default);
        ViewPaymentViewModel? GetActiveContractPayment(int id);
        PaymentOperationResult UpdatePaymentSchedule(
            EditContractViewModel contract,
            ContractPaymentScheduleSubmission schedule,
            string serverPath);
        PaymentOperationResult RecordPayment(ViewPaymentViewModel payment);
        PaymentOperationResult RecordSelectedCheques(BulkChequeReceiptViewModel receipt);
        bool PreparePaymentForRetry(ViewPaymentViewModel payment);
        PaymentOperationResult BouncePayment(
            int paymentId,
            string reason,
            bool sendEmail,
            string templatePath,
            string attachmentsPath);
    }
}
