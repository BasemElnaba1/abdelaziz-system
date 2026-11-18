using System;
using HossamFullAuth.ViewModels.CloseContract;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.Tenant;
using HossamFullAuth.ViewModels.Termination;
using HossamFullAuth.ViewModels.Unit;
using System.Collections.Generic;
using System.Threading.Tasks;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.CaseContract;
using HossamFullAuth.ViewModels.Payment;

namespace HossamFullAuth.Services.Contract
{
    public interface IContractManagerService
    {
        ContractCreatePreparation PrepareCreate(DateTime today);
        void PrepareCreateViewModel(CreateContractViewModel contract);
        ViewContractViewModel? BuildEditViewModel(int id);
        void PrepareEditViewModel(ViewContractViewModel contract);
        ContractOperationResult CreateContract(
            CreateContractViewModel contract,
            ContractPaymentScheduleSubmission schedule);
        Task<ContractOperationResult> UpdateContractAsync(
            EditContractViewModel contract,
            ContractPaymentScheduleSubmission schedule,
            CancellationToken cancellationToken = default);
        Task<ContractOperationResult> RenewContractAsync(
            CreateContractViewModel contract,
            ContractPaymentScheduleSubmission schedule);
        ViewContractViewModel? BuildRenewalViewModel(int id, DateTime today);
        void PrepareRenewalViewModel(ViewContractViewModel contract);
        ContractLookupOptions GetLookupOptions(ContractLookupMode mode);
        IEnumerable<CustomizeViewContractViewModel> GetAllContracts();
        ContractIndexViewModel BuildIndexViewModel(DateTime today);
        ViewContractViewModel Get(int id);
        int NoVacantsUnits();
        int NoOfTenants();
        List<ViewUnitViewModel> GetAllEmptyUnit(int projectId);
        List<ViewUnitViewModel> GetAllOccupiesUnits();
        List<ViewTenantViewModel> GetAllTenants();
        ViewUnitViewModel GetUnit(int id);
        ViewTenantViewModel GetTenant(int id);
        void EditDeposit(EditContractViewModel editContract, string serverPath);
        IEnumerable<CustomizeViewContractViewModel> Search(int tenant, int unit, string status);
        IEnumerable<ViewUnitViewModel> GetAllUnit();
        IEnumerable<CustomizeViewContractViewModel> Search(string tawtheeqNo, string status);
        Task<ViewContractViewModel?> GetClosableContractAsync(
            int id,
            CancellationToken cancellationToken = default);
        Task<CreateCloseContractViewModel?> BuildCloseContractViewModelAsync(
            int contractId,
            DateTime date,
            CancellationToken cancellationToken = default);
        ViewContractViewModel? GetCaseEligibleContract(int id);
        CreateCaseContractViewModel? BuildCaseContractViewModel(int contractId, DateTime date);
        ViewTerminationViewModel? BuildTerminationViewModel(int id, DateTime today);
        ContractOperationResult TerminateContract(CreateTerminationViewModel termination);
        Task<ContractOperationResult> CloseContractAsync(
            CreateCloseContractViewModel closeContract,
            string serverPath,
            CancellationToken cancellationToken = default);
        ContractOperationResult CaseContract(
            CreateCaseContractViewModel caseContract,
            string serverPath);
        IEnumerable<ViewProjectViewModel> GetAllProjectHavingEmptyUnits();
        Task<bool> ArePaymentsDueThroughCollectedAsync(
            int contractId,
            DateTime dueThrough,
            CancellationToken cancellationToken = default);
        Task<bool> AreAllPaymentsCollectedAsync(
            int contractId,
            CancellationToken cancellationToken = default);
        ViewProjectViewModel GetProject(int id);

        void ContractPayments(ICollection<ViewPaymentViewModel> viewPaymentViewModels,
            ICollection<Models.Entities.Payment> paymentModels, TypeOfPayment contractTypeOfPayment);

        List<ViewProjectViewModel> GetAllProject();
        List<ViewUnitViewModel> GetAllUnitByProjectId(int id);
        List<ViewUnitViewModel> GetAllOccupiesUnitsByProject(int id);
        ViewTerminationViewModel GetTerminate(int id);
        ViewCloseContractViewModel GetClose(int id);
        IEnumerable<CustomizeViewContractViewModel> GetAllContractsWillCloseByProjectId(DateTime now, DateTime dateTime, int projectId);
       List<CustomizeViewContractViewModel> GetAllContractsWillClose(DateTime now, DateTime addMonths);

        void SendMail(int id);
        bool SendRenewalNotice(int id, decimal amount, string templatePath);
        bool SendEvacuationNotice(int id, string evacuation, DateTime date, string templatePath);
        bool SendAnnouncementNotice(int id, string announcing, string templatePath);
        List<CustomizeViewContractViewModel> GetAllExpContract();
        ViewContractViewModel GetTest(int i);
        List<CustomizeViewContractViewModel> GetAllRenewedContract(DateTime month, int projectId);
        IEnumerable<CustomizeViewContractViewModel> GetAllContractsWillCloseByProjectId(DateTime addMonths, int projectId);
        ContractOperationResult AddNote(int contractId, string? note);
        void EditNotes(EditContractNotesViewModel notes);
        void Case(CreateCaseContractViewModel model, string mapPath);
        ViewCaseContractViewModel GetCase(int id);
    }
}
