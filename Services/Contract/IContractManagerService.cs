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
        bool CheckAllPayments(ICollection<Models.Entities.Payment> payments);
        ViewContractViewModel CreateNew(CreateContractViewModel contract, string serverPath);
        ContractCreatePreparation PrepareCreate(DateTime today);
        void PrepareCreateViewModel(CreateContractViewModel contract);
        ViewContractViewModel? BuildEditViewModel(int id);
        void PrepareEditViewModel(ViewContractViewModel contract);
        ContractOperationResult CreateContract(
            CreateContractViewModel contract,
            ContractPaymentScheduleSubmission schedule,
            string serverPath);
        ContractOperationResult UpdateContract(
            EditContractViewModel contract,
            ContractPaymentScheduleSubmission schedule,
            string serverPath);
        ContractOperationResult RenewContract(
            CreateContractViewModel contract,
            ContractPaymentScheduleSubmission schedule,
            string serverPath);
        ViewContractViewModel? BuildRenewalViewModel(int id, DateTime today);
        void PrepareRenewalViewModel(ViewContractViewModel contract);
        ContractLookupOptions GetLookupOptions(ContractLookupMode mode);
        IEnumerable<CustomizeViewContractViewModel> GetAllContracts();
        ContractIndexViewModel BuildIndexViewModel(DateTime today);
        ViewContractViewModel Get(int id);
        void Edit(EditContractViewModel contract, bool flage, string serverPath);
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
        void Terminate(CreateTerminationViewModel terminationViewModel, string serverPath);
        ViewContractViewModel? GetClosableContract(int id);
        CreateCloseContractViewModel? BuildCloseContractViewModel(int contractId, DateTime date);
        ViewContractViewModel? GetCaseEligibleContract(int id);
        CreateCaseContractViewModel? BuildCaseContractViewModel(int contractId, DateTime date);
        ViewTerminationViewModel? BuildTerminationViewModel(int id, DateTime today);
        ContractOperationResult TerminateContract(
            CreateTerminationViewModel termination,
            string serverPath);
        ContractOperationResult CloseContract(
            CreateCloseContractViewModel closeContract,
            string serverPath);
        ContractOperationResult CaseContract(
            CreateCaseContractViewModel caseContract,
            string serverPath);
        IEnumerable<ViewProjectViewModel> GetAllProjectHavingEmptyUnits();
        bool CheckPayments(int id);
        bool CheckAllPayments(int id);
        void Close(CreateCloseContractViewModel closeContract, string serverPath);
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
        ViewContractViewModel ReNewContract(CreateContractViewModel contract, string mapPath);
        List<CustomizeViewContractViewModel> GetAllRenewedContract(DateTime month, int projectId);
        IEnumerable<CustomizeViewContractViewModel> GetAllContractsWillCloseByProjectId(DateTime addMonths, int projectId);
        void EditNotes(EditContractNotesViewModel notes);
        void Case(CreateCaseContractViewModel model, string mapPath);
        ViewCaseContractViewModel GetCase(int id);
    }
}
