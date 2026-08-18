using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.TaxPayment;
using HossamFullAuth.ViewModels.CaseContract;
using HossamFullAuth.ViewModels.CloseContract;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.Tenant;
using HossamFullAuth.ViewModels.Termination;
using HossamFullAuth.ViewModels.Unit;
using Type = HossamFullAuth.Models.Enums.Type;

namespace HossamFullAuth.Services.Contract
{
    public class ContractManagerService : IContractManagerService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ITaxPaymentManagerService _taxPaymentManagerService;

        public ContractManagerService(
            IUnitOfWork unitOfWork,
            ITaxPaymentManagerService taxPaymentManagerService)
        {
            _unitOfWork = unitOfWork;
            _taxPaymentManagerService = taxPaymentManagerService;
        }

        public ContractCreatePreparation PrepareCreate(DateTime today)
        {
            if (NoVacantsUnits() <= 0)
            {
                return new ContractCreatePreparation(null, "Unit");
            }

            if (NoOfTenants() <= 0)
            {
                return new ContractCreatePreparation(null, "Tenant");
            }

            var model = new CreateContractViewModel
            {
                CreateDate = today,
                StartDate = today,
                EndDate = today.AddYears(1).AddDays(-1),
                NoOfPayments = 1,
                ContractState = ContractState.New,
                HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes,
                Deposit = new ViewModels.Deposit.ViewDepositViewModel
                {
                    DepositType = DepositType.ChequeWithOutDate,
                    ChequeWithOutDate = new ViewModels.ChequeWithOutDate.ViewChequeWithOutDateViewModel()
                }
            };
            PrepareCreateViewModel(model);
            return new ContractCreatePreparation(model);
        }

        public void PrepareCreateViewModel(CreateContractViewModel contract)
        {
            var projects = GetAllProjectHavingEmptyUnits().ToList();
            contract.ProjectOptions = projects;
            var selectedProjectId = contract.Unit?.ProjectId
                                    ?? projects.FirstOrDefault()?.Id;
            contract.UnitOptions = selectedProjectId.HasValue
                ? GetAllEmptyUnit(selectedProjectId.Value)
                : [];
            contract.TenantOptions = GetAllTenants();
            contract.RentInstallmentCount = Math.Max(
                contract.Payments.Count(payment => payment.Type == PaymentType.RentPayment) - 1,
                1);
        }

        public ViewContractViewModel? BuildEditViewModel(int id)
        {
            var contract = Get(id);
            if (contract?.Unit == null)
            {
                return null;
            }

            var projects = GetAllProjectHavingEmptyUnits().ToList();
            if (projects.All(project => project.Id != contract.Unit.ProjectId)
                && contract.Unit.Project != null)
            {
                projects.Add(contract.Unit.Project);
            }

            contract.ProjectOptions = projects;
            var units = GetAllEmptyUnit(contract.Unit.ProjectId);
            if (units.All(unit => unit.Id != contract.UnitId))
            {
                units.Add(contract.Unit);
            }

            contract.UnitOptions = units;
            contract.TenantOptions = GetAllTenants();
            contract.RentInstallmentCount = Math.Max(
                contract.Payments.Count(payment => payment.Type == PaymentType.RentPayment) - 1,
                0);
            return contract;
        }

        public void PrepareEditViewModel(ViewContractViewModel contract)
        {
            var prepared = BuildEditViewModel(contract.Id);
            if (prepared == null)
            {
                contract.ProjectOptions = [];
                contract.UnitOptions = [];
                contract.TenantOptions = GetAllTenants();
                return;
            }

            contract.ProjectOptions = prepared.ProjectOptions;
            contract.UnitOptions = prepared.UnitOptions;
            contract.TenantOptions = prepared.TenantOptions;
            contract.Unit ??= prepared.Unit;
            contract.Tenant ??= prepared.Tenant;
            contract.RentInstallmentCount = prepared.RentInstallmentCount;
        }

        public ViewContractViewModel? BuildRenewalViewModel(int id, DateTime today)
        {
            var contract = Get(id);
            if (contract == null || contract.ContractState != ContractState.New)
            {
                return null;
            }

            contract.CreateDate = today;
            contract.StartDate = contract.EndDate;
            contract.EndDate = contract.EndDate.AddYears(1).AddDays(-1);
            contract.ContractState = ContractState.New;
            contract.SignAtt = string.Empty;
            contract.RentInstallmentCount = Math.Max(
                contract.Payments.Count(payment => payment.Type == PaymentType.RentPayment) - 1,
                0);
            return contract;
        }

        public void PrepareRenewalViewModel(ViewContractViewModel contract)
        {
            var current = Get(contract.Id);
            if (current == null)
            {
                return;
            }

            contract.Unit ??= current.Unit;
            contract.Tenant ??= current.Tenant;
            contract.RentInstallmentCount = Math.Max(
                contract.Payments.Count(payment => payment.Type == PaymentType.RentPayment) - 1,
                0);
        }

        public ContractLookupOptions GetLookupOptions(ContractLookupMode mode)
        {
            var projects = GetAllProject();
            var firstProjectId = projects.FirstOrDefault()?.Id;
            IReadOnlyList<ViewUnitViewModel> units = firstProjectId.HasValue
                ? mode == ContractLookupMode.Occupied
                    ? GetAllOccupiesUnitsByProject(firstProjectId.Value)
                    : GetAllUnitByProjectId(firstProjectId.Value)
                : [];
            return new ContractLookupOptions(projects, units, GetAllTenants());
        }

        public ContractOperationResult CreateContract(
            CreateContractViewModel contract,
            ContractPaymentScheduleSubmission schedule,
            string serverPath)
        {
            var validation = PopulateAndValidateSchedule(
                contract,
                schedule,
                "Generate a complete payment schedule before creating the contract.",
                validateDates: true,
                roundSubmittedTax: false);
            if (validation.Count > 0)
            {
                return ContractOperationResult.Failure(validation);
            }

            var saved = CreateNew(contract, serverPath);
            return ContractOperationResult.Success(saved.Id);
        }

        public ContractOperationResult UpdateContract(
            EditContractViewModel contract,
            ContractPaymentScheduleSubmission schedule,
            string serverPath)
        {
            if (Get(contract.Id) == null)
            {
                return ContractOperationResult.Failure(string.Empty, "This contract no longer exists.");
            }

            var validation = PopulateAndValidateSchedule(
                contract,
                schedule,
                "Generate a complete payment schedule before saving the contract.",
                validateDates: true,
                roundSubmittedTax: true);
            if (validation.Count > 0)
            {
                return ContractOperationResult.Failure(validation);
            }

            Edit(contract, true, serverPath);
            return ContractOperationResult.Success(contract.Id);
        }

        public ContractOperationResult RenewContract(
            CreateContractViewModel contract,
            ContractPaymentScheduleSubmission schedule,
            string serverPath)
        {
            var currentContract = Get(contract.Id);
            if (currentContract == null || currentContract.ContractState != ContractState.New)
            {
                return ContractOperationResult.Failure(string.Empty,
                    "Only an active contract can be renewed.");
            }

            var validation = PopulateAndValidateSchedule(
                contract,
                schedule,
                "Generate a complete payment schedule before confirming renewal.",
                validateDates: false,
                roundSubmittedTax: false);
            if (validation.Count > 0)
            {
                return ContractOperationResult.Failure(validation);
            }

            var saved = ReNewContract(contract, serverPath);
            return ContractOperationResult.Success(saved.Id);
        }

        private List<ContractOperationError> PopulateAndValidateSchedule(
            ViewContractViewModel contract,
            ContractPaymentScheduleSubmission schedule,
            string incompleteScheduleMessage,
            bool validateDates,
            bool roundSubmittedTax)
        {
            var errors = new List<ContractOperationError>();
            var scheduleIsComplete = contract.NoOfPayments > 0
                                     && schedule.Ids.Count >= contract.NoOfPayments
                                     && schedule.Dates.Count >= contract.NoOfPayments
                                     && schedule.Amounts.Count >= contract.NoOfPayments
                                     && schedule.Types.Count >= contract.NoOfPayments
                                     && schedule.States.Count >= contract.NoOfPayments
                                     && (contract.TypeOfPayment != TypeOfPayment.Cheque
                                         || schedule.BankNames.Count >= contract.NoOfPayments
                                         && schedule.ChequeNumbers.Count >= contract.NoOfPayments);
            if (!scheduleIsComplete)
            {
                errors.Add(new ContractOperationError(nameof(contract.NoOfPayments),
                    incompleteScheduleMessage));
                return errors;
            }

            contract.Payments.Clear();
            for (var index = 0; index < contract.NoOfPayments; index++)
            {
                if (!int.TryParse(schedule.Ids[index], out var paymentId)
                    || !DateTime.TryParse(schedule.Dates[index], out var paymentDate)
                    || !decimal.TryParse(schedule.Amounts[index], out var paymentAmount)
                    || !Enum.TryParse<State>(schedule.States[index], out var paymentState))
                {
                    errors.Add(new ContractOperationError(nameof(contract.Payments),
                        $"Payment schedule row {index + 1} contains an invalid value."));
                    continue;
                }

                contract.Payments.Add(BuildPayment(
                    contract,
                    schedule,
                    index,
                    paymentId,
                    paymentDate,
                    paymentAmount,
                    paymentState));
            }

            if (errors.Count > 0)
            {
                return errors;
            }

            var rentAmount = contract.Payments
                .Where(payment => payment.Type == PaymentType.RentPayment)
                .Sum(payment => payment.Amount);
            var taxAmount = contract.Payments
                .Where(payment => payment.Type == PaymentType.VatPayment)
                .Sum(payment => payment.Amount);
            var tenant = GetTenant(contract.TenantId);
            if (tenant == null)
            {
                errors.Add(new ContractOperationError(nameof(contract.TenantId), "Select a valid tenant."));
            }
            else if (tenant.Type == Type.HossamFullAuth)
            {
                var expectedTax = rentAmount
                                  * (contract.HossamFullAuthTaxes == HossamFullAuthTaxes.WithTaxes
                                      ? 0.05m
                                      : 0m);
                var submittedTax = roundSubmittedTax ? Math.Round(taxAmount, 2) : taxAmount;
                if (expectedTax != submittedTax)
                {
                    errors.Add(new ContractOperationError(nameof(contract.HossamFullAuthTaxes),
                        "The VAT entry does not match the selected tax treatment."));
                }
            }
            else
            {
                contract.HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes;
            }

            if (rentAmount != contract.ContractAmount)
            {
                errors.Add(new ContractOperationError(nameof(contract.ContractAmount),
                    "The down payment and standalone installments must total the contract value."));
            }

            if (validateDates && contract.StartDate >= contract.EndDate)
            {
                errors.Add(new ContractOperationError(nameof(contract.EndDate),
                    "End date must be after the start date."));
            }

            return errors;
        }

        private static ViewPaymentViewModel BuildPayment(
            ViewContractViewModel contract,
            ContractPaymentScheduleSubmission schedule,
            int index,
            int paymentId,
            DateTime paymentDate,
            decimal paymentAmount,
            State paymentState) => new()
        {
            Id = paymentId,
            Amount = paymentAmount,
            ContractId = contract.Id,
            Date = paymentDate,
            State = paymentState,
            TypeOfPayment = contract.TypeOfPayment,
            Type = schedule.Types[index] == "0" ? PaymentType.VatPayment : PaymentType.RentPayment,
            Chqeue = contract.TypeOfPayment == TypeOfPayment.Cheque
                ? new ViewModels.Cheque.ViewChequeViewModel
                {
                    ReceivedDate = paymentDate,
                    Amount = paymentAmount,
                    BankName = schedule.BankNames[index] ?? string.Empty,
                    ChequeNo = schedule.ChequeNumbers[index] ?? string.Empty
                }
                : null,
            Cash = contract.TypeOfPayment == TypeOfPayment.Cash
                ? new ViewModels.Cash.ViewCashViewModel
                {
                    Amount = paymentAmount,
                    ReceivedDate = paymentDate
                }
                : null,
            Transfer = contract.TypeOfPayment == TypeOfPayment.BankTransfer
                ? new ViewModels.Transfer.ViewTransferViewModel { Amount = paymentAmount }
                : null,
            CashId = contract.TypeOfPayment == TypeOfPayment.Cash ? 0 : null,
            ChqeueId = contract.TypeOfPayment == TypeOfPayment.Cheque ? 0 : null,
            TransferId = contract.TypeOfPayment == TypeOfPayment.BankTransfer ? 0 : null
        };

        public ViewContractViewModel? GetClosableContract(int id)
        {
            var contract = Get(id);
            return contract != null
                   && contract.ContractState == ContractState.New
                   && CheckAllPayments(contract.Id)
                ? contract
                : null;
        }

        public CreateCloseContractViewModel? BuildCloseContractViewModel(int contractId, DateTime date)
        {
            return GetClosableContract(contractId) == null
                ? null
                : new CreateCloseContractViewModel { ContractId = contractId, Date = date };
        }

        public ViewContractViewModel? GetCaseEligibleContract(int id)
        {
            var contract = Get(id);
            return contract?.ContractState == ContractState.New ? contract : null;
        }

        public CreateCaseContractViewModel? BuildCaseContractViewModel(int contractId, DateTime date)
        {
            return GetCaseEligibleContract(contractId) == null
                ? null
                : new CreateCaseContractViewModel { ContractId = contractId, Date = date };
        }

        public ViewTerminationViewModel? BuildTerminationViewModel(int id, DateTime today)
        {
            var contract = GetCaseEligibleContract(id);
            return contract == null
                ? null
                : new ViewTerminationViewModel
                {
                    Date = today,
                    ContractId = contract.Id,
                    Contract = contract
                };
        }

        public ContractOperationResult TerminateContract(
            CreateTerminationViewModel termination,
            string serverPath)
        {
            var contract = GetCaseEligibleContract(termination.ContractId);
            if (contract == null)
            {
                return ContractOperationResult.Failure(string.Empty,
                    "Only an active contract can be terminated.");
            }

            termination.Contract = contract;
            if (termination.Date < contract.StartDate || termination.Date > contract.EndDate)
            {
                return ContractOperationResult.Failure(nameof(termination.Date),
                    "Termination date must be within the active contract period.");
            }

            Terminate(termination, serverPath);
            return ContractOperationResult.Success(contract.Id);
        }

        public ContractOperationResult CloseContract(
            CreateCloseContractViewModel closeContract,
            string serverPath)
        {
            if (GetClosableContract(closeContract.ContractId) == null)
            {
                return ContractOperationResult.Failure(string.Empty,
                    "The contract must be active and all payments must be clear before closing.");
            }

            Close(closeContract, serverPath);
            return ContractOperationResult.Success(closeContract.ContractId);
        }

        public ContractOperationResult CaseContract(
            CreateCaseContractViewModel caseContract,
            string serverPath)
        {
            if (GetCaseEligibleContract(caseContract.ContractId) == null)
            {
                return ContractOperationResult.Failure(string.Empty,
                    "Only an active contract can be moved to case status.");
            }

            Case(caseContract, serverPath);
            return ContractOperationResult.Success(caseContract.ContractId);
        }

        private static void PrepareNewContractGraph(Models.Entities.Contract contract)
        {
            var userId = ApplicationUserService.GetUser()?.Id;
            contract.CreatedByUser = userId;
            contract.UpdatedByUser = userId;
            contract.Notes ??= string.Empty;
            contract.SignAtt ??= string.Empty;
            contract.TawtheeqAtt ??= string.Empty;

            static void Stamp(Models.BaseModel entity, string id)
            {
                entity.CreatedByUser ??= id;
                entity.UpdatedByUser ??= id;
            }

            if (string.IsNullOrWhiteSpace(userId)) return;
            if (contract.Deposit != null)
            {
                Stamp(contract.Deposit, userId);
                if (contract.Deposit.Cash != null)
                {
                    Stamp(contract.Deposit.Cash, userId);
                    contract.Deposit.Cash.BankStateAtt ??= string.Empty;
                    contract.Deposit.Cash.DepositRecAtt ??= string.Empty;
                }
                if (contract.Deposit.Cheque != null)
                {
                    Stamp(contract.Deposit.Cheque, userId);
                    contract.Deposit.Cheque.BankName ??= string.Empty;
                    contract.Deposit.Cheque.ChequeNo ??= string.Empty;
                    contract.Deposit.Cheque.CopyAtt ??= string.Empty;
                    contract.Deposit.Cheque.DateOfCollectAtt ??= string.Empty;
                    contract.Deposit.Cheque.BankStateAtt ??= string.Empty;
                }
                if (contract.Deposit.ChequeWithOutDate != null) Stamp(contract.Deposit.ChequeWithOutDate, userId);
            }

            foreach (var payment in contract.Payments)
            {
                Stamp(payment, userId);
                payment.Notes ??= string.Empty;
                if (payment.Cash != null)
                {
                    Stamp(payment.Cash, userId);
                    payment.Cash.BankStateAtt ??= string.Empty;
                    payment.Cash.DepositRecAtt ??= string.Empty;
                }
                if (payment.Chqeue != null)
                {
                    Stamp(payment.Chqeue, userId);
                    payment.Chqeue.BankName ??= string.Empty;
                    payment.Chqeue.ChequeNo ??= string.Empty;
                    payment.Chqeue.CopyAtt ??= string.Empty;
                    payment.Chqeue.DateOfCollectAtt ??= string.Empty;
                    payment.Chqeue.BankStateAtt ??= string.Empty;
                }
                if (payment.Transfer != null)
                {
                    Stamp(payment.Transfer, userId);
                    payment.Transfer.TransferApprovalAtt ??= string.Empty;
                    payment.Transfer.BankStateAtt ??= string.Empty;
                }
            }
        }

        private string CreateInvoiceNo(DateTime starDate)
        {
            string result;
            string inNo = $"INV/{DateTime.Now.Year}/001";
            var tempContract = _unitOfWork.ContractRepository.GetLast();
            if (tempContract == null)
            {
                return inNo;
            }
            else
            {
                string[] invoiceStrings = tempContract.InvoiceNo.Split('/');
                if (starDate.Year == int.Parse(invoiceStrings[1]))
                {
                    int temp = int.Parse(invoiceStrings[2]);
                    temp = temp + 1;
                    string tempString;
                    if (temp < 10)
                    {
                        tempString = $"00{temp}";
                    }
                    else if (temp >= 10 && temp < 100)
                    {
                        tempString = $"0{temp}";

                    }
                    else
                    {
                        tempString = $"{temp}";

                    }

                    result = $"INV/{starDate.Year}/{tempString}";
                }
                else
                {
                    result = $"INV/{starDate.Year}/001";
                }

            }

            return result;
        }

        //Create
        public ViewContractViewModel CreateNew(CreateContractViewModel newContract, string serverPath)
        {
            System.IO.Directory.CreateDirectory(serverPath);
            newContract.Tenant = _unitOfWork.TenantRepository
                .GetIncludeIdeIdentificationsAndContracts(newContract.TenantId).TenantModelToViewModel();
            newContract.Unit = _unitOfWork.UnitRepository.Get(newContract.UnitId).UnitModelToViewModel();
            newContract.ContractState = ContractState.New;
            switch (newContract.Deposit.DepositType)
            {
                case DepositType.Cash:
                    newContract.Deposit.Cash.BankState =
                        AttachmentService.CheckFileAbleToSave(newContract.Deposit.Cash.BankStateAtt)
                            ? AttachmentService.SaveImg(newContract.Deposit.Cash.BankStateAtt, serverPath, "Contract")
                            : null;
                    break;
                case DepositType.Cheque:
                    newContract.Deposit.Cheque.CopyAtt =
                        AttachmentService.CheckFileAbleToSave(newContract.Deposit.Cheque.CopyAttachment)
                            ? AttachmentService.SaveImg(newContract.Deposit.Cheque.CopyAttachment, serverPath,
                                "Contract")
                            : null;
                    break;
            }

            newContract.Id = 0;

            var resultContract = newContract.ContractViewModelToModel();
            resultContract.SignAtt = AttachmentService.CheckFileAbleToSave(newContract.SignAttachment)
                ? AttachmentService.SaveImg(newContract.SignAttachment, serverPath, "Contract")
                : newContract.SignAtt;
            resultContract.TawtheeqAtt = AttachmentService.CheckFileAbleToSave(newContract.TawtheeqAttachment)
                ? AttachmentService.SaveImg(newContract.TawtheeqAttachment, serverPath, "Contract")
                : newContract.TawtheeqAtt;
            var paymnets = new List<Models.Entities.Payment>();
            foreach (var p in newContract.Payments)
            {
                paymnets.Add(new Models.Entities.Payment()
                {
                    Amount = p.Amount,
                    Date = p.Date,
                    State = State.PendingPayment,
                    Type = p.Type,
                    TypeOfPayment = p.TypeOfPayment,
                    Cash = newContract.TypeOfPayment == TypeOfPayment.Cash
                        ? new Cash() {Id = 0, Amount = p.Amount, ReceivedDate = p.Date}
                        : null,
                    Chqeue = newContract.TypeOfPayment == TypeOfPayment.Cheque
                        ? new Cheque()
                        {
                            Id = 0,
                            Amount = p.Amount,
                            ReceivedDate = p.Date,
                            BankName = p.Chqeue.BankName,
                            ChequeNo = p.Chqeue.ChequeNo
                        }
                        : null,
                    Transfer = newContract.TypeOfPayment == TypeOfPayment.BankTransfer
                        ? new Transfer() {Id = 0, Amount = p.Amount}
                        : null,
                    CashId = newContract.TypeOfPayment == TypeOfPayment.Cash ? 0 : (int?) null,
                    ChqeueId = newContract.TypeOfPayment == TypeOfPayment.Cheque ? 0 : (int?) null,
                    TransferId = newContract.TypeOfPayment == TypeOfPayment.BankTransfer ? 0 : (int?) null,
                    Id = 0
                });
            }

            resultContract.Payments = paymnets;
            resultContract.InvoiceNo = CreateInvoiceNo(DateTime.Now);
            PrepareNewContractGraph(resultContract);
            var tempContract = _unitOfWork.ContractRepository.Add(resultContract);
            if (_unitOfWork.CommitChanges() > 0)
            {
                var unit = _unitOfWork.UnitRepository.Get(newContract.UnitId);
                unit.State = UnitState.Occupied;
                var history = new Models.Entities.UnitHistory()
                {
                    Id = 0,
                    UnitId = newContract.UnitId,
                    Unit = unit,
                    Date = newContract.StartDate,
                    State = UnitState.Occupied
                };
                history.CreatedByUser = ApplicationUserService.GetUser()?.Id;
                history.UpdatedByUser = ApplicationUserService.GetUser()?.Id;
                _unitOfWork.UnitHistoryRepository.Add(history);
                _unitOfWork.CommitChanges();
            }

            if (resultContract.Tenant.Type == Type.HossamFullAuth)
            {
                var ownerId = _unitOfWork.ProjectRepository.Get(resultContract.Unit.ProjectId).OwnerId;
                if (ownerId.HasValue)
                {
                    _taxPaymentManagerService.Generate(resultContract.Payments,
                        ownerId.Value, resultContract.CreateContractDate, resultContract.EndDate);
                }
            }

            var result = tempContract.ContractModelToViewModel();
            result.Payments = tempContract.Payments.Select(l => l.PaymentModelToViewModel()).ToList();
            return result;

        }

        public ViewContractViewModel ReNewContract(CreateContractViewModel newContract, string serverPath)
        {
            System.IO.Directory.CreateDirectory(serverPath);
            newContract.Tenant = _unitOfWork.TenantRepository
                .GetIncludeIdeIdentificationsAndContracts(newContract.TenantId).TenantModelToViewModel();
            newContract.Unit = _unitOfWork.UnitRepository.Get(newContract.UnitId).UnitModelToViewModel();
            newContract.ContractState = ContractState.New;
            newContract.DepositId = newContract.DepositId;
            newContract.Deposit = _unitOfWork.DepositRepository
                .GetIncludeCashAndChequeAndWithOutDate(newContract.DepositId).DepositModelToViewModel();
            var oldContract = _unitOfWork.ContractRepository.Get(newContract.Id);
            oldContract.ContractState = ContractState.ReNew;
            var contractIdOld = newContract.Id;
            newContract.Id = 0;

            var resultContract = newContract.ContractViewModelToModel();
            resultContract.Deposit =
                _unitOfWork.DepositRepository.GetIncludeCashAndChequeAndWithOutDate(newContract.DepositId);
            resultContract.SignAtt = AttachmentService.CheckFileAbleToSave(newContract.SignAttachment)
                ? AttachmentService.SaveImg(newContract.SignAttachment, serverPath, "Contract")
                : newContract.SignAtt;
            resultContract.TawtheeqAtt = AttachmentService.CheckFileAbleToSave(newContract.TawtheeqAttachment)
                ? AttachmentService.SaveImg(newContract.TawtheeqAttachment, serverPath, "Contract")
                : newContract.TawtheeqAtt;
            // resultContract.TawtheeqAtt = oldContract.TawtheeqAtt;
            var paymnets = new List<Models.Entities.Payment>();
            foreach (var p in newContract.Payments)
            {
                paymnets.Add(new Models.Entities.Payment()
                {
                    Amount = p.Amount,
                    Date = p.Date,
                    State = State.PendingPayment,
                    Type = p.Type,
                    TypeOfPayment = p.TypeOfPayment,
                    Cash = newContract.TypeOfPayment == TypeOfPayment.Cash
                        ? new Cash() {Id = 0, Amount = p.Amount, ReceivedDate = p.Date}
                        : null,
                    Chqeue = newContract.TypeOfPayment == TypeOfPayment.Cheque
                        ? new Cheque()
                        {
                            Id = 0,
                            Amount = p.Amount,
                            ReceivedDate = p.Date,
                            BankName = p.Chqeue.BankName,
                            ChequeNo = p.Chqeue.ChequeNo
                        }
                        : null,
                    Transfer = newContract.TypeOfPayment == TypeOfPayment.BankTransfer
                        ? new Transfer() {Id = 0, Amount = p.Amount}
                        : null,
                    CashId = newContract.TypeOfPayment == TypeOfPayment.Cash ? 0 : (int?) null,
                    ChqeueId = newContract.TypeOfPayment == TypeOfPayment.Cheque ? 0 : (int?) null,
                    TransferId = newContract.TypeOfPayment == TypeOfPayment.BankTransfer ? 0 : (int?) null,
                    Id = 0
                });
            }

            resultContract.Payments = paymnets;
            resultContract.InvoiceNo = CreateInvoiceNo(DateTime.Now);
            PrepareNewContractGraph(resultContract);
            var tempContract = _unitOfWork.ContractRepository.Add(resultContract);
            if (_unitOfWork.CommitChanges() > 0)
            {
                var unit = _unitOfWork.UnitRepository.Get(newContract.UnitId);
                unit.State = UnitState.Occupied;
                var renewalHistory = new Models.Entities.UnitHistory()
                {
                    Id = 0,
                    UnitId = newContract.UnitId,
                    Unit = unit,
                    Date = newContract.StartDate,
                    State = UnitState.Occupied
                };
                renewalHistory.CreatedByUser = ApplicationUserService.GetUser()?.Id;
                renewalHistory.UpdatedByUser = ApplicationUserService.GetUser()?.Id;
                _unitOfWork.UnitHistoryRepository.Add(renewalHistory);
                var list = _unitOfWork.MultiUnitRepository.GetAllUnitsByContractId(contractIdOld).ToList();
                if (list.Any())
                {
                    foreach (var item in list)
                    {
                        var multiUnit = _unitOfWork.UnitRepository.Get(item.UnitId);
                        multiUnit.State = UnitState.Occupied;
                        var multiUnitHistory = new Models.Entities.UnitHistory()
                        {
                            Id = 0,
                            UnitId = item.UnitId,
                            Unit = multiUnit,
                            Date = newContract.StartDate,
                            State = UnitState.Occupied
                        };
                        multiUnitHistory.CreatedByUser = ApplicationUserService.GetUser()?.Id;
                        multiUnitHistory.UpdatedByUser = ApplicationUserService.GetUser()?.Id;
                        _unitOfWork.UnitHistoryRepository.Add(multiUnitHistory);
                    }

                    foreach (var item in list)
                    {
                        _unitOfWork.MultiUnitRepository.Add(new Models.Entities.MultiUnit()
                        {
                            Id = 0,
                            UnitId = item.UnitId,
                            ContractId = tempContract.Id
                        });
                    }

                    _unitOfWork.CommitChanges();
                }

                _unitOfWork.CommitChanges();
            }

            if (resultContract.Tenant.Type == Type.HossamFullAuth)
            {
                var ownerId = _unitOfWork.ProjectRepository.Get(resultContract.Unit.ProjectId).OwnerId;
                if (ownerId.HasValue)
                {
                    _taxPaymentManagerService.Generate(resultContract.Payments,
                        ownerId.Value, resultContract.CreateContractDate, resultContract.EndDate);
                }
            }

            var result = tempContract.ContractModelToViewModel();
            result.Payments = tempContract.Payments.Select(l => l.PaymentModelToViewModel()).ToList();
            return result;
        }

        public List<CustomizeViewContractViewModel> GetAllRenewedContract(DateTime month, int projectId)
        {
            return _unitOfWork.ContractRepository.GetAllRenewedContract(month, projectId)
                .Select(c => c.CustomizeContractModelToViewModel("")).ToList();
        }

        public IEnumerable<CustomizeViewContractViewModel> GetAllContractsWillCloseByProjectId(DateTime addMonths,
            int projectId)
        {
            throw new NotImplementedException();
        }

        public void EditNotes(EditContractNotesViewModel notes)
        {
            var currentContract = _unitOfWork.ContractRepository.Get(notes.Id);
            if (currentContract != null)
            {

                currentContract.Notes = notes.Notes;
                _unitOfWork.ContractRepository.Edit(currentContract);
                _unitOfWork.CommitChanges();
            }
        }

        public IEnumerable<CustomizeViewContractViewModel> GetAllRenewedContractByProjectId(DateTime addMonths,
            int projectId)
        {
            return _unitOfWork.ContractRepository.GetAllRenewedContract(addMonths, projectId)
                .Select(c => c.CustomizeContractModelToViewModel("")).ToList();
        }

        //Edit
        public void Edit(EditContractViewModel contract, bool flage, string serverPath)
        {
            System.IO.Directory.CreateDirectory(serverPath);
            var currentContract =
                _unitOfWork.ContractRepository
                    .GetContractIncludeDepositAndTenantAndUnitAndPaymentsAndProjectOfUnitAndTenantIdentification(
                        contract.Id);
            currentContract.Payments = _unitOfWork.PaymentRepository.GetByContractId(contract.Id);
            currentContract.CreateContractDate = contract.CreateDate;
            currentContract.StartDate = contract.StartDate;
            currentContract.EndDate = contract.EndDate;
            currentContract.Notes = contract.Notes;
            currentContract.HossamFullAuthTaxes = contract.HossamFullAuthTaxes;
            currentContract.TenantId = contract.TenantId;
            currentContract.ContractAmount = contract.ContractAmount;
            currentContract.TawtheeqNo = contract.TawtheeqNo;
            currentContract.NoOfPayments = contract.NoOfPayments;
            currentContract.ContractState = currentContract.ContractState;
            currentContract.InvoiceNo = currentContract.InvoiceNo;
            currentContract.DepositId = currentContract.DepositId;
            currentContract.SignAtt = AttachmentService.CheckFileAbleToSave(contract.SignAttachment)
                ? AttachmentService.SaveImg(contract.SignAttachment, serverPath, "Contract")
                : contract.SignAtt ?? currentContract.SignAtt ?? string.Empty;
            currentContract.TawtheeqAtt = AttachmentService.CheckFileAbleToSave(contract.TawtheeqAttachment)
                ? AttachmentService.SaveImg(contract.TawtheeqAttachment, serverPath, "Contract")
                : contract.TawtheeqAtt ?? currentContract.TawtheeqAtt ?? string.Empty;
            //currentContract.Deposit.DepositType = contract.Deposit.DepositType;
            //switch (contract.Deposit.DepositType)
            //{
            //    case DepositType.Cash:
            //        currentContract.Deposit.UpdatedDate = DateTime.Now;
            //        currentContract.Deposit.Cash.Amount = contract.Deposit.Cash.Amount;
            //        currentContract.Deposit.Cash.UpdatedDate = DateTime.Now;
            //        currentContract.Deposit.Cash.ReceivedDate = contract.Deposit.Cash.ReceivedDate;
            //        currentContract.Deposit.Cash.DateInsideAccount = contract.Deposit.Cash.DateInsideAccount;
            //        currentContract.Deposit.Cash.BankStateAtt =
            //            AttachmentService.CheckFileAbleToSave(contract.Deposit.Cash.BankStateAtt)
            //                ? AttachmentService.SaveImg(contract.Deposit.Cash.BankStateAtt, serverPath, "Contract")
            //                : contract.Deposit.Cash.BankState;
            //        break;
            //    case DepositType.Cheque:
            //        currentContract.Deposit.UpdatedDate = DateTime.Now;
            //        currentContract.Deposit.Cheque.UpdatedDate = DateTime.Now;
            //        currentContract.Deposit.Cheque.Amount = contract.Deposit.Cheque.Amount;
            //        currentContract.Deposit.Cheque.BankName = contract.Deposit.Cheque.BankName;
            //        currentContract.Deposit.Cheque.ChequeNo = contract.Deposit.Cheque.ChequeNo;
            //        currentContract.Deposit.Cheque.ReceivedDate = contract.Deposit.Cheque.ReceivedDate;
            //        currentContract.Deposit.Cheque.DateInsideAccount = contract.Deposit.Cheque.DateInsideAccount;
            //        currentContract.Deposit.Cheque.DateOfCollect = contract.Deposit.Cheque.DateOfCollect;
            //        currentContract.Deposit.Cheque.CopyAtt =
            //            AttachmentService.CheckFileAbleToSave(contract.Deposit.Cheque.CopyAttachment)
            //                ? AttachmentService.SaveImg(contract.Deposit.Cheque.CopyAttachment, serverPath, "Contract")
            //                : contract.Deposit.Cheque.CopyAtt;
            //        currentContract.Deposit.Cheque.DateOfCollectAtt =
            //            AttachmentService.CheckFileAbleToSave(contract.Deposit.Cheque.DateOfCollectAttachment)
            //                ? AttachmentService.SaveImg(contract.Deposit.Cheque.DateOfCollectAttachment, serverPath,
            //                    "Contract")
            //                : contract.Deposit.Cheque.DateOfCollectAtt;
            //        currentContract.Deposit.Cheque.BankStateAtt =
            //            AttachmentService.CheckFileAbleToSave(contract.Deposit.Cheque.BankStateAttachment)
            //                ? AttachmentService.SaveImg(contract.Deposit.Cheque.BankStateAttachment, serverPath,
            //                    "Contract")
            //                : contract.Deposit.Cheque.BankStateAtt;
            //        break;
            //    case DepositType.ChequeWithOutDate:
            //        currentContract.Deposit.UpdatedDate = DateTime.Now;
            //        currentContract.Deposit.ChequeWithOutDate.UpdatedDate = DateTime.Now;
            //        currentContract.Deposit.ChequeWithOutDate.Amount = contract.Deposit.ChequeWithOutDate.Amount;
            //        break;
            //}


            currentContract.UpdatedDate = DateTime.Now;
            if (currentContract.UnitId != contract.UnitId)
            {
                var unitFree = _unitOfWork.UnitRepository.Get(currentContract.UnitId);
                var unitNotFree = _unitOfWork.UnitRepository.Get(contract.UnitId);
                unitNotFree.State = UnitState.Occupied;
                unitFree.State = UnitState.Vacant;
                _unitOfWork.UnitRepository.Edit(unitFree);
                _unitOfWork.UnitRepository.Edit(unitNotFree);
                _unitOfWork.CommitChanges();
                currentContract.UnitId = contract.UnitId;
            }
            else
            {
                currentContract.UnitId = currentContract.UnitId;
            }

            _unitOfWork.ContractRepository.Edit(currentContract);
            _unitOfWork.CommitChanges();
            //Payments 
            ContractPayments(contract.Payments, currentContract.Payments, contract.TypeOfPayment);
        }

        private DepositType CheckDepositType(int depositId)
        {
            return _unitOfWork.DepositRepository.Get(depositId).DepositType;
        }

        public void EditDeposit(EditContractViewModel editContract, string serverPath)

        {
            bool falg = false;
            DepositType type = CheckDepositType(editContract.DepositId);
            if (type == editContract.Deposit.DepositType)
            {
                falg = true;
            }

            var currentDeposit =
                _unitOfWork.DepositRepository.GetIncludeCashAndChequeAndWithOutDate(editContract.DepositId);
            if (falg)
            {
                //edit
                switch (editContract.Deposit.DepositType)
                {
                    case DepositType.Cash:
                        currentDeposit.Cash.ReceivedDate = editContract.Deposit.Cash.ReceivedDate;
                        currentDeposit.Cash.DateInsideAccount = editContract.Deposit.Cash.DateInsideAccount;
                        currentDeposit.Cash.Amount = editContract.Deposit.Cash.Amount;
                        currentDeposit.Cash.BankStateAtt =
                            AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cash.BankStateAtt)
                                ? AttachmentService.SaveImg(editContract.Deposit.Cash.BankStateAtt, serverPath,
                                    "Contract")
                                : editContract.Deposit.Cash.BankState;
                        currentDeposit.Cash.UpdatedDate = DateTime.Now;
                        break;
                    case DepositType.Cheque:
                        currentDeposit.Cheque.BankName = editContract.Deposit.Cheque.BankName;
                        currentDeposit.Cheque.ChequeNo = editContract.Deposit.Cheque.ChequeNo;
                        currentDeposit.Cheque.ReceivedDate = editContract.Deposit.Cheque.ReceivedDate;
                        currentDeposit.Cheque.DateInsideAccount = editContract.Deposit.Cheque.DateInsideAccount;
                        currentDeposit.Cheque.DateOfCollect = editContract.Deposit.Cheque.DateOfCollect;
                        currentDeposit.Cheque.Amount = editContract.Deposit.Cheque.Amount;
                        currentDeposit.Cheque.CopyAtt =
                            AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cheque.CopyAttachment)
                                ? AttachmentService.SaveImg(editContract.Deposit.Cheque.CopyAttachment, serverPath,
                                    "Contract")
                                : editContract.Deposit.Cheque.CopyAtt;
                        currentDeposit.Cheque.DateOfCollectAtt =
                            AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cheque.DateOfCollectAttachment)
                                ? AttachmentService.SaveImg(editContract.Deposit.Cheque.DateOfCollectAttachment,
                                    serverPath, "Contract")
                                : editContract.Deposit.Cheque.DateOfCollectAtt;
                        currentDeposit.Cheque.BankStateAtt =
                            AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cheque.BankStateAttachment)
                                ? AttachmentService.SaveImg(editContract.Deposit.Cheque.BankStateAttachment, serverPath,
                                    "Contract")
                                : editContract.Deposit.Cheque.BankStateAtt;
                        currentDeposit.Cheque.UpdatedDate = DateTime.Now;
                        break;
                    case DepositType.ChequeWithOutDate:
                        currentDeposit.ChequeWithOutDate.Amount = editContract.Deposit.ChequeWithOutDate.Amount;
                        currentDeposit.ChequeWithOutDate.UpdatedDate = DateTime.Now;
                        break;

                }

                currentDeposit.UpdatedDate = DateTime.Now;
                _unitOfWork.DepositRepository.Edit(currentDeposit);
                _unitOfWork.CommitChanges();
            }
            else
            {
                switch (type)
                {
                    case DepositType.Cash:
                        _unitOfWork.CashRepository.Remove(currentDeposit.Cash.Id);
                        _unitOfWork.CommitChanges();
                        break;
                    case DepositType.Cheque:
                        _unitOfWork.ChequeRepository.Remove(currentDeposit.Cheque.Id);
                        _unitOfWork.CommitChanges();
                        break;
                    case DepositType.ChequeWithOutDate:
                        _unitOfWork.ChequeWithOutDateRepository.Remove(currentDeposit.ChequeWithOutDate.Id);
                        _unitOfWork.CommitChanges();
                        break;

                }

                currentDeposit.DepositType = editContract.Deposit.DepositType;
                //create
                switch (editContract.Deposit.DepositType)
                {
                    case DepositType.Cash:
                        var cash = _unitOfWork.CashRepository.Add(new Cash
                        {
                            Id = 0,
                            ReceivedDate = editContract.Deposit.Cash.ReceivedDate,
                            DateInsideAccount = editContract.Deposit.Cash.DateInsideAccount,
                            Amount = editContract.Deposit.Cash.Amount,
                            BankStateAtt = AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cash.BankStateAtt)
                                ? AttachmentService.SaveImg(editContract.Deposit.Cash.BankStateAtt, serverPath,
                                    "Contract")
                                : editContract.Deposit.Cash.BankState,
                        });
                        _unitOfWork.CommitChanges();
                        currentDeposit.CashId = cash.Id;
                        currentDeposit.Cash = cash;
                        break;
                    case DepositType.Cheque:
                        var cheque = _unitOfWork.ChequeRepository.Add(new Cheque
                        {
                            Id = 0,
                            BankName = editContract.Deposit.Cheque.BankName,
                            ChequeNo = editContract.Deposit.Cheque.ChequeNo,
                            ReceivedDate = editContract.Deposit.Cheque.ReceivedDate,
                            DateInsideAccount = editContract.Deposit.Cheque.DateInsideAccount,
                            DateOfCollect = editContract.Deposit.Cheque.DateOfCollect,
                            Amount = editContract.Deposit.Cheque.Amount,
                            CopyAtt = AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cheque.CopyAttachment)
                                ? AttachmentService.SaveImg(editContract.Deposit.Cheque.CopyAttachment, serverPath,
                                    "Contract")
                                : editContract.Deposit.Cheque.CopyAtt,
                            DateOfCollectAtt =
                                AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cheque
                                    .DateOfCollectAttachment)
                                    ? AttachmentService.SaveImg(editContract.Deposit.Cheque.DateOfCollectAttachment,
                                        serverPath, "Contract")
                                    : editContract.Deposit.Cheque.DateOfCollectAtt,
                            BankStateAtt =
                                AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cheque.BankStateAttachment)
                                    ? AttachmentService.SaveImg(editContract.Deposit.Cheque.BankStateAttachment,
                                        serverPath, "Contract")
                                    : editContract.Deposit.Cheque.BankStateAtt
                        });
                        _unitOfWork.CommitChanges();
                        currentDeposit.ChequeId = cheque.Id;
                        currentDeposit.Cheque = cheque;
                        break;
                    case DepositType.ChequeWithOutDate:
                        var chequeWithOutDate = _unitOfWork.ChequeWithOutDateRepository.Add(new ChequeWithOutDate
                        {
                            Id = 0,
                            Amount = editContract.Deposit.ChequeWithOutDate.Amount
                        });
                        _unitOfWork.CommitChanges();
                        currentDeposit.ChequeWithOutDateId = chequeWithOutDate.Id;
                        currentDeposit.ChequeWithOutDate = chequeWithOutDate;
                        break;

                }

                currentDeposit.UpdatedDate = DateTime.Now;
                _unitOfWork.DepositRepository.Edit(currentDeposit);
                _unitOfWork.CommitChanges();
            }

        }


        public ViewContractViewModel Get(int id)
        {
            var result = _unitOfWork.ContractRepository
                .GetContractIncludeDepositAndTenantAndUnitAndPaymentsAndProjectOfUnitAndTenantIdentification(id);
            if (result != null)
            {
                var temp = result.ContractModelToViewModel();
                temp.Deposit = result.Deposit.DepositModelToViewModel();
                temp.Unit = result.Unit.UnitModelToViewModel();
                temp.Tenant = result.Tenant.TenantModelToViewModel();
                temp.Unit.Project = result.Unit.Project.ProjectModelToViewModel();
                temp.Unit.Project.Owner = result.Unit.Project.Owner?.OwnerModelToViewModel();
                foreach (var payment in result.Payments.Where(l => !l.IsDeleted))
                {
                    switch (payment.TypeOfPayment)
                    {
                        case TypeOfPayment.Cash:
                            var tempPaymentCash = payment.PaymentModelToViewModel();
                            tempPaymentCash.Cash = payment.Cash.CashModelToViewModel();
                            temp.Payments.Add(tempPaymentCash);
                            break;
                        case TypeOfPayment.BankTransfer:
                            var tempPaymentBankTransfer = payment.PaymentModelToViewModel();
                            tempPaymentBankTransfer.Transfer = payment.Transfer.TransferModelToViewModel();
                            temp.Payments.Add(tempPaymentBankTransfer);
                            break;
                        case TypeOfPayment.Cheque:
                            var tempPaymentCheque = payment.PaymentModelToViewModel();
                            tempPaymentCheque.Chqeue = payment.Chqeue.ChequeModelToViewModel();
                            temp.Payments.Add(tempPaymentCheque);
                            break;
                    }

                }

                temp.RemainingDays = temp.ContractState == ContractState.New
                    ? Math.Max((temp.EndDate - DateTime.Today).Days, 0)
                    : 0;

                return temp;
            }

            return null;
        }

        public IEnumerable<CustomizeViewContractViewModel> GetAllContracts()
        {
            return _unitOfWork.ContractRepository.GetAllContract().Select(c => c.CustomizeContractModelToViewModel(""));
        }

        public ContractIndexViewModel BuildIndexViewModel(DateTime today)
        {
            var contracts = GetAllContracts().ToList();
            foreach (var contract in contracts)
            {
                contract.RemainingDays = Math.Max((contract.EndDate - today).Days, 0);
                contract.IsExpiringSoon = contract.ContractState == ContractState.New
                                          && contract.EndDate >= today
                                          && contract.EndDate <= today.AddDays(30);
            }
            var projects = contracts
                .GroupBy(contract => new { contract.ProjectId, contract.ProjectName })
                .Select(group => new ContractProjectOptionViewModel(
                    group.Key.ProjectId,
                    group.Key.ProjectName ?? string.Empty))
                .OrderBy(project => project.ProjectName)
                .ToList();
            var activeContracts = contracts
                .Where(contract => contract.ContractState == ContractState.New)
                .ToList();
            return new ContractIndexViewModel(
                contracts,
                projects,
                new ContractSummaryViewModel(
                    activeContracts.Count,
                    activeContracts.Count(contract => contract.EndDate >= today && contract.EndDate <= today.AddDays(30)),
                    contracts.Count(contract => contract.ContractState == ContractState.ReNew),
                    activeContracts.Sum(contract => contract.ContractAmount)));
        }

        public List<ViewUnitViewModel> GetAllOccupiesUnits()
        {
            return _unitOfWork.UnitRepository.GetAllOccupiesUnits().Select(u => u.UnitModelToViewModel()).ToList();

        }

        public List<ViewTenantViewModel> GetAllTenants()
        {
            return _unitOfWork.TenantRepository.GetAllNotDeletedIncludeIdeIdentifications()
                .Select(t => t.TenantModelToViewModel()).ToList();
        }

        public List<ViewUnitViewModel> GetAllEmptyUnit(int projectId)
        {
            return _unitOfWork.UnitRepository.GetAllEmptyUnit(projectId).Select(u => u.UnitModelToViewModel()).ToList();

        }

        public ViewTenantViewModel GetTenant(int id)
        {
            return _unitOfWork.TenantRepository.GetIncludeIdeIdentificationsAndContracts(id)?.TenantModelToViewModel();
        }

        public ViewUnitViewModel GetUnit(int id)
        {
            return _unitOfWork.UnitRepository.Get(id)?.UnitModelToViewModel();
        }

        public int NoOfTenants()
        {
            return _unitOfWork.TenantRepository.Count();
        }

        public int NoVacantsUnits()
        {
            return _unitOfWork.UnitRepository.NoVacantsUnits();
        }

        public IEnumerable<CustomizeViewContractViewModel> Search(int tenant, int unit, string status)
        {
            if (tenant == 0 && unit == 0)
            {
                return new List<CustomizeViewContractViewModel>();
            }

            if (tenant == 0 && unit != 0)
            {
                return _unitOfWork.ContractRepository.SearchByUnit(unit, status);
            }

            if (tenant != 0 && unit == 0)
            {
                return _unitOfWork.ContractRepository.SearchByTenant(tenant, status);
            }

            if (!(tenant == 0 && unit == 0))
            {
                return _unitOfWork.ContractRepository.SearchByTenantAndUnit(tenant, unit, status);
            }

            return null;
        }

        public IEnumerable<ViewUnitViewModel> GetAllUnit()
        {
            var units = _unitOfWork.UnitRepository.GetAllNotDeletedIncludeProjectAndOwner();
            var viewUnitViewModels = new List<ViewUnitViewModel>();
            foreach (var item in units)
            {
                var tempUnit = item.UnitModelToViewModel();
                tempUnit.Project = item.Project.ProjectModelToViewModel();
                tempUnit.Project.Owner = item.Project.Owner.OwnerModelToViewModel();
                viewUnitViewModels.Add(tempUnit);
            }

            return viewUnitViewModels;
        }

        public IEnumerable<CustomizeViewContractViewModel> Search(string tawtheeqNo, string status)
        {
            return _unitOfWork.ContractRepository.SearchByTawtheeqNo(tawtheeqNo, status);
        }

        public void Terminate(CreateTerminationViewModel terminationViewModel, string serverPath)
        {
            System.IO.Directory.CreateDirectory(serverPath);
            var currentUserId = ApplicationUserService.GetUser()?.Id;
            var tempContract =
                _unitOfWork.ContractRepository.GetContractIncludePayments(terminationViewModel.ContractId);
            if (tempContract != null)
            {
                tempContract.Payments =
                    _unitOfWork.PaymentRepository.GetByContractIdRentPaymnet(terminationViewModel.ContractId);
                if (tempContract.Payments.Count(l => l.State == State.BouncePayment) == 0)
                {
                    terminationViewModel.ADDC =
                        AttachmentService.CheckFileAbleToSave(terminationViewModel.ADDCAttachment)
                            ? AttachmentService.SaveImg(terminationViewModel.ADDCAttachment, serverPath, "Contract")
                            : string.Empty;
                    terminationViewModel.Letter =
                        AttachmentService.CheckFileAbleToSave(terminationViewModel.LetterAttachment)
                            ? AttachmentService.SaveImg(terminationViewModel.LetterAttachment, serverPath, "Contract")
                            : string.Empty;
                    terminationViewModel.PaymentApproval =
                        AttachmentService.CheckFileAbleToSave(terminationViewModel.PaymentApprovalAttachment)
                            ? AttachmentService.SaveImg(terminationViewModel.PaymentApprovalAttachment, serverPath,
                                "Contract")
                            : string.Empty;
                    terminationViewModel.Tawtheeq =
                        AttachmentService.CheckFileAbleToSave(terminationViewModel.TawtheeqAttachment)
                            ? AttachmentService.SaveImg(terminationViewModel.TawtheeqAttachment, serverPath, "Contract")
                            : string.Empty;
                    terminationViewModel.Contract = tempContract.ContractModelToViewModel();
                    var result = terminationViewModel.TerminationViewModelToModel();
                    result.CreatedByUser = currentUserId;
                    result.UpdatedByUser = currentUserId;
                    result.TerminationDetails ??= string.Empty;
                    result.AddcAtt ??= string.Empty;
                    result.LetterAtt ??= string.Empty;
                    result.PaymentApprovalAtt ??= string.Empty;
                    result.TawtheeqAtt ??= string.Empty;
                    result.Refunds = new List<Refunds>();
                    result.Id = 0;
                    _unitOfWork.TerminationRepository.Add(result);

                    var amountPerDay = tempContract.ContractAmount /
                                       ((decimal) tempContract.EndDate.Subtract(tempContract.StartDate).TotalDays);
                    var terminationAmount = amountPerDay *
                                            ((decimal) terminationViewModel.Date.Subtract(tempContract.StartDate)
                                                .TotalDays);
                    var paymentBefore = tempContract.Payments.Where(p =>
                        p.Date < DateTime.Parse(terminationViewModel.Date.ToShortDateString())).ToList();
                    var paymentAfter = tempContract.Payments.Where(p =>
                        p.Date > DateTime.Parse(terminationViewModel.Date.ToShortDateString())).ToList();
                    decimal amountDecimal = (paymentBefore.LastOrDefault()?.Amount) ?? 0;
                    //Models.Entities.Payment currentPayment = null;

                    Models.Entities.Payment currentPayment = new Models.Entities.Payment();
                    if (paymentBefore.Count == 0)
                    {
                        currentPayment = _unitOfWork.PaymentRepository.GetByContractId(tempContract.Id)
                            .OrderBy(l => l.Id).FirstOrDefault();
                        _unitOfWork.PaymentRepository.Add(new Models.Entities.Payment()
                        {
                            Amount = terminationAmount,
                            CashId = currentPayment.CashId,
                            ChqeueId = currentPayment.ChqeueId,
                            ContractId = currentPayment.ContractId,
                            Date = terminationViewModel.Date,
                            TypeOfPayment = currentPayment.TypeOfPayment,
                            Id = 0,
                            State = State.ClearPayment,
                            Type = PaymentType.RentPayment,
                            Notes = string.Empty,
                            CreatedByUser = currentUserId,
                            UpdatedByUser = currentUserId
                        });


                        result.Refunds.Add(
                            new Refunds()
                            {
                                Chqeue = currentPayment.Chqeue,
                                Transfer = currentPayment.Transfer,
                                Cash = currentPayment.Cash,
                                Id = 0,
                                Date = currentPayment.Date,
                                Amount = tempContract.ContractAmount - terminationAmount,
                                CashId = currentPayment.CashId,
                                ChqeueId = currentPayment.ChqeueId,
                                TerminationId = 0,
                                TransferId = currentPayment.TransferId,
                                Type = PaymentType.RentPayment,
                                CreatedByUser = currentUserId,
                                UpdatedByUser = currentUserId,
                            });
                        foreach (var p in paymentAfter)
                        {
                            _unitOfWork.PaymentRepository.Remove(p.Id);
                        }

                        tempContract.ContractAmount = terminationAmount;
                        tempContract.EndDate = terminationViewModel.Date;
                        tempContract.ContractState = ContractState.Terminate;
                        tempContract.UpdatedDate = DateTime.Now;
                        tempContract.UpdatedByUser = ApplicationUserService.GetUser().Id;
                        var tempUnit = _unitOfWork.UnitRepository.Get(terminationViewModel.Contract.UnitId);
                        tempUnit.State = UnitState.Vacant;
                        _unitOfWork.UnitHistoryRepository.Add(new Models.Entities.UnitHistory()
                        {
                            Unit = tempUnit,
                            Id = 0,
                            State = UnitState.Vacant,
                            Date = terminationViewModel.Date,
                            UnitId = terminationViewModel.Contract.UnitId,
                            CreatedByUser = currentUserId,
                            UpdatedByUser = currentUserId,
                        });
                        var list = _unitOfWork.MultiUnitRepository.GetAllUnitsByContractId(tempContract.Id);
                        if (list.Any())
                        {
                            foreach (var item in list)
                            {
                                var MultiUnit = _unitOfWork.UnitRepository.Get(item.UnitId);
                                MultiUnit.State = UnitState.Vacant;
                                _unitOfWork.UnitHistoryRepository.Add(new Models.Entities.UnitHistory()
                                {
                                    Unit = MultiUnit,
                                    Id = 0,
                                    State = UnitState.Vacant,
                                    Date = terminationViewModel.Date,
                                    UnitId = item.UnitId
                                });
                            }

                            _unitOfWork.CommitChanges();
                        }

                        _unitOfWork.CommitChanges();

                    }
                    else
                    {
                        var currentDate = (paymentBefore.Count == 0
                            ? tempContract.StartDate
                            : paymentBefore.LastOrDefault().Date);

                        //var t = terminationViewModel.Date.Subtract(currentDate).TotalDays;

                        currentPayment.Amount =
                            amountPerDay * ((decimal) terminationViewModel.Date.Subtract(currentDate)
                                .TotalDays);

                        currentPayment.Date = new DateTime(terminationViewModel.Date.Year, terminationViewModel.Date.Month, terminationViewModel.Date.Day);

                        currentPayment.UpdatedDate = DateTime.Now;
                        currentPayment.UpdatedByUser = ApplicationUserService.GetUser().Id;
                        switch (tempContract.TypeOfPayment)
                        {
                            case TypeOfPayment.BankTransfer:
                                currentPayment.Transfer = new Transfer();
                                currentPayment.Transfer.Amount =
                                    amountPerDay * ((decimal) terminationViewModel.Date
                                        .Subtract(currentDate).TotalDays);
                                currentPayment.Transfer.UpdatedDate = DateTime.Now;
                                currentPayment.Transfer.UpdatedByUser = ApplicationUserService.GetUser().Id;
                                break;
                            case TypeOfPayment.Cash:
                                currentPayment.Cash = new Cash();
                                currentPayment.Cash.Amount =
                                    amountPerDay * ((decimal) terminationViewModel.Date
                                        .Subtract(currentDate).TotalDays);
                                currentPayment.Cash.UpdatedDate = DateTime.Now;
                                currentPayment.Cash.UpdatedByUser = ApplicationUserService.GetUser().Id;
                                break;
                            case TypeOfPayment.Cheque:
                                currentPayment.Chqeue = new Cheque();
                                currentPayment.Chqeue.Amount =
                                    amountPerDay * ((decimal) terminationViewModel.Date
                                        .Subtract(currentDate).TotalDays);
                                currentPayment.Chqeue.ReceivedDate = currentPayment.Date;
                                currentPayment.Chqeue.UpdatedDate = DateTime.Now;
                                currentPayment.Chqeue.UpdatedByUser = ApplicationUserService.GetUser().Id;
                                break;
                        }


                        result.Refunds.Add(new Refunds()
                        {
                            Amount = amountDecimal - currentPayment.Amount,
                            Chqeue = currentPayment.Chqeue,
                            Transfer = currentPayment.Transfer,
                            Cash = currentPayment.Cash,
                            Id = 0,
                            Date = currentPayment.Date,
                            CashId = currentPayment.CashId,
                            ChqeueId = currentPayment.ChqeueId,
                            TerminationId = 0,
                            TransferId = currentPayment.TransferId,
                            Type = currentPayment.Type
                        });

                        foreach (var p in paymentAfter)
                        {
                            result.Refunds.Add(new Refunds()
                            {
                                Chqeue = p.Chqeue,
                                Transfer = p.Transfer,
                                Cash = p.Cash,
                                Id = 0,
                                Date = p.Date,
                                Amount = p.Amount,
                                CashId = p.CashId,
                                ChqeueId = p.ChqeueId,
                                TerminationId = 0,
                                TransferId = p.TransferId,
                                Type = p.Type,
                            });
                            _unitOfWork.PaymentRepository.Remove(p.Id);
                        }

                        tempContract.ContractAmount = terminationAmount;
                        tempContract.EndDate = terminationViewModel.Date;
                        tempContract.ContractState = ContractState.Terminate;
                        tempContract.UpdatedDate = DateTime.Now;
                        tempContract.UpdatedByUser = ApplicationUserService.GetUser().Id;

                        var tempUnit = _unitOfWork.UnitRepository.Get(terminationViewModel.Contract.UnitId);
                        tempUnit.State = UnitState.Vacant;

                        _unitOfWork.UnitHistoryRepository.Add(new Models.Entities.UnitHistory()
                        {
                            Unit = tempUnit,
                            Id = 0,
                            State = UnitState.Vacant,
                            Date = terminationViewModel.Date,
                            UnitId = terminationViewModel.Contract.UnitId,
                        });
                        var list = _unitOfWork.MultiUnitRepository.GetAllUnitsByContractId(tempContract.Id);
                        _unitOfWork.CommitChanges();

                        if (list.Any())
                        {
                            foreach (var item in list)
                            {
                                var MultiUnit = _unitOfWork.UnitRepository.Get(item.UnitId);
                                MultiUnit.State = UnitState.Vacant;
                                _unitOfWork.UnitHistoryRepository.Add(new Models.Entities.UnitHistory()
                                {
                                    Unit = MultiUnit,
                                    Id = 0,
                                    State = UnitState.Vacant,
                                    Date = terminationViewModel.Date,
                                    UnitId = item.UnitId
                                });
                            }

                            _unitOfWork.CommitChanges();
                        }

                        _unitOfWork.CommitChanges();
                    }
                }
            }
        }

        private void Terminate(int contractId)
        {
            var payments = _unitOfWork.PaymentRepository.GetByContractId(contractId);
            foreach (var payment in payments)
            {
                if (payment.Date > DateTime.Now)
                {
                    _unitOfWork.PaymentRepository.Remove(payment.Id);
                }
            }

            _unitOfWork.CommitChanges();
        }

        public bool CheckPayments(int id)
        {
            return _unitOfWork.PaymentRepository.CheckPayment(id);
        }

        public bool CheckAllPayments(int id)
        {
            return _unitOfWork.PaymentRepository.CheckAllPayments(id);
        }

        public bool CheckAllPayments(ICollection<Models.Entities.Payment> payments)
        {
            bool flag = true;
            foreach (var payment in payments)
            {
                if (payment.State == State.ClearPayment) continue;
                flag = false;
                break;
            }

            return flag;
        }

        public void Close(CreateCloseContractViewModel closeContract, string serverPath)
        {
            var contract = _unitOfWork.ContractRepository.GetContractIncludePayments(closeContract.Id);
            if (contract != null && contract.ContractState == ContractState.New &&
                CheckAllPayments(contract.Payments))
            {
                _unitOfWork.CloseContractRepository.Add(
                    new CloseContract()
                    {

                        Id = 0,
                        Contract = contract,
                        ContractId = closeContract.ContractId,
                        ContractClosingFormAtt =
                            AttachmentService.CheckFileAbleToSave(closeContract.ContractClosingFormAtt)
                                ? AttachmentService.SaveImg(closeContract.ContractClosingFormAtt, serverPath,
                                    "Contract")
                                : null,
                        ExpensesBillAtt = AttachmentService.CheckFileAbleToSave(closeContract.ExpensesBillAtt)
                            ? AttachmentService.SaveImg(closeContract.ExpensesBillAtt, serverPath, "Contract")
                            : null,
                        WaterAndElectriyBillAtt =
                            AttachmentService.CheckFileAbleToSave(closeContract.WaterAndElectriyBillAtt)
                                ? AttachmentService.SaveImg(closeContract.WaterAndElectriyBillAtt, serverPath,
                                    "Contract")
                                : null,
                        Date = closeContract.Date
                    }
                );
                contract.ContractState = ContractState.Close;
                contract.UpdatedDate = DateTime.Now;
                contract.UpdatedByUser = ApplicationUserService.GetUser().Id;
                var unit = _unitOfWork.UnitRepository.Get(contract.UnitId);
                unit.State = UnitState.Vacant;
                _unitOfWork.UnitHistoryRepository.Add(new Models.Entities.UnitHistory()
                {
                    Unit = unit,
                    Id = contract.UnitId,
                    State = UnitState.Vacant,
                    Date = closeContract.Date,
                    UnitId = contract.UnitId
                });
                var list = _unitOfWork.MultiUnitRepository.GetAllUnitsByContractId(contract.Id);
                if (list.Any())
                {
                    foreach (var item in list)
                    {
                        var MultiUnit = _unitOfWork.UnitRepository.Get(item.UnitId);
                        MultiUnit.State = UnitState.Vacant;
                        _unitOfWork.UnitHistoryRepository.Add(new Models.Entities.UnitHistory()
                        {
                            Unit = MultiUnit,
                            Id = 0,
                            State = UnitState.Vacant,
                            Date = closeContract.Date,
                            UnitId = item.UnitId
                        });
                    }

                    _unitOfWork.CommitChanges();
                }

                _unitOfWork.CommitChanges();
            }
        }

        public IEnumerable<ViewProjectViewModel> GetAllProjectHavingEmptyUnits()
        {
            return _unitOfWork.ProjectRepository.GetAllProjectHavingEmptyUnits()
                .Select(p => p.ProjectModelToViewModel());

        }

        public ViewProjectViewModel GetProject(int id)
        {
            var unit = _unitOfWork.ProjectRepository.GetProjectIncludeOwner(id);
            if (unit != null)
            {
                var unitViewModel = unit.ProjectModelToViewModel();
                unitViewModel.Owner = unit.Owner.OwnerModelToViewModel();
                return unitViewModel;
            }

            return null;
        }

        public void ContractPayments(ICollection<ViewPaymentViewModel> viewPaymentViewModels,
            ICollection<Models.Entities.Payment> paymentModels, TypeOfPayment contractTypeOfPayment)
        {
            List<ViewPaymentViewModel> viewPayments = new List<ViewPaymentViewModel>();
            List<Models.Entities.Payment> payments = new List<Models.Entities.Payment>();

            foreach (var payment in paymentModels)
            {
                payments.Add(payment);
            }

            foreach (var payment in viewPaymentViewModels)
            {

                viewPayments.Add(payment);
            }

            for (int i = 0; i < payments.Count; i++)
            {
                bool falg = true;
                for (int j = 0; j < viewPayments.Count; j++)
                {
                    if (viewPayments[j].Id == payments[i].Id)
                    {
                        falg = false;
                    }
                }

                if (falg)
                {
                    _unitOfWork.PaymentRepository.Remove(payments[i].Id);
                    _unitOfWork.CommitChanges();
                }

            }

            for (int i = 0; i < viewPayments.Count; i++)
            {
                if (viewPayments[i].Id == 0)
                {
                    var temp = viewPayments[i].PaymentViewModelToModel();
                    switch (viewPayments[i].TypeOfPayment)
                    {
                        case TypeOfPayment.BankTransfer:
                            temp.TransferId = 0;
                            temp.Transfer = new Transfer()
                            {
                                Id = 0,
                                Amount = viewPayments[i].Amount
                            };
                            break;
                        case TypeOfPayment.Cash:
                            temp.CashId = 0;
                            temp.Cash = new Cash()
                            {
                                Id = 0,
                                Amount = viewPayments[i].Amount,
                                ReceivedDate = viewPayments[i].Date,
                            };
                            break;
                        case TypeOfPayment.Cheque:
                            temp.ChqeueId = 0;
                            temp.Chqeue = new Cheque()
                            {
                                Id = 0,
                                Amount = viewPayments[i].Amount,
                                ReceivedDate = viewPayments[i].Date,
                                BankName = viewPayments[i].Chqeue.BankName,
                                ChequeNo = viewPayments[i].Chqeue.ChequeNo,
                            };
                            break;

                    }

                    _unitOfWork.PaymentRepository.Add(temp);
                    _unitOfWork.CommitChanges();
                }
            }

            for (int i = 0; i < viewPayments.Count; i++)
            {
                for (int j = 0; j < payments.Count; j++)
                {
                    if (viewPayments[i].Id != 0 && viewPayments[i].Id == payments[j].Id &&
                        payments[j].State != State.ClearPayment)
                    {
                        payments[j].Amount = viewPayments[i].Amount;
                        payments[j].ContractId = viewPayments[i].ContractId;
                        payments[j].Date = viewPayments[i].Date;
                        payments[j].Type = viewPayments[i].Type;
                        payments[j].UpdatedDate = DateTime.Now;
                        switch (payments[j].TypeOfPayment)
                        {
                            case TypeOfPayment.Cash:
                                payments[j].Cash.Amount = viewPayments[i].Amount;
                                payments[j].Cash.ReceivedDate = viewPayments[i].Date;
                                payments[j].Cash.UpdatedDate = DateTime.Now;
                                break;
                            case TypeOfPayment.BankTransfer:
                                payments[j].Transfer.Amount = viewPayments[i].Amount;
                                payments[j].Transfer.UpdatedDate = DateTime.Now;
                                break;
                            case TypeOfPayment.Cheque:
                                payments[j].Chqeue.UpdatedDate = DateTime.Now;
                                payments[j].Chqeue.Amount = viewPayments[i].Amount;
                                payments[j].Chqeue.ReceivedDate = viewPayments[i].Date;
                                payments[j].Chqeue.BankName = viewPayments[i].Chqeue.BankName;
                                payments[j].Chqeue.ChequeNo = viewPayments[i].Chqeue.ChequeNo;
                                break;

                        }

                        _unitOfWork.PaymentRepository.Edit(payments[j]);
                        _unitOfWork.CommitChanges();
                    }
                }
            }
        }

        public List<ViewProjectViewModel> GetAllProject()
        {
            return _unitOfWork.ProjectRepository.GetAllNotDeleted().Select(p => p.ProjectModelToViewModel()).ToList();

        }

        public List<ViewUnitViewModel> GetAllUnitByProjectId(int id)
        {
            return _unitOfWork.UnitRepository.GetAllUnitbyProjectId(id).Select(p => p.UnitModelToViewModel()).ToList();
        }

        public List<ViewUnitViewModel> GetAllOccupiesUnitsByProject(int id)
        {
            return _unitOfWork.UnitRepository.GetAllOccupiesUnitsByProject(id).Select(p => p.UnitModelToViewModel())
                .ToList();
        }

        public ViewTerminationViewModel GetTerminate(int id)
        {
            var tempTermination = _unitOfWork.TerminationRepository.GetByContractId(id);
            if (tempTermination == null)
            {
                return null;
            }

            var tempTerminationViewModel = tempTermination.TerminationModelToViewModel();
            tempTerminationViewModel.Refunds =
                tempTermination.Refunds.Select(l => l.RefundsModelToViewModel()).ToList();
            return tempTerminationViewModel;
        }

        public ViewCloseContractViewModel GetClose(int id)
        {
            return _unitOfWork.CloseContractRepository.GetByContractId(id).CloseContractModelToViewModel();
        }

        public IEnumerable<CustomizeViewContractViewModel> GetAllContractsWillCloseByProjectId(DateTime now,
            DateTime dateTime, int projectId)
        {
            return _unitOfWork.ContractRepository.GetAllContractsWillCloseByProjectId(now, dateTime, projectId)
                .Select(c => c.CustomizeContractModelToViewModel("")).ToList();
        }


        public List<CustomizeViewContractViewModel> GetAllContractsWillClose(DateTime now,
            DateTime addMonths)
        {
            //return _unitOfWork.ContractRepository.GetAllContractsWillClose(now, addMonths)
            //    .Select(c => c.CustomizeContractModelToViewModel("")).ToList();

            return _unitOfWork.ContractRepository.GetAllContractsWillClose(now, addMonths).ToList();
        }

        public void SendMail(int id)
        {
            var contract = _unitOfWork.ContractRepository.Get(id);
            if (contract != null)
            {
                contract.IsSend = true;
                contract.SendDate = DateTime.Now;
                _unitOfWork.CommitChanges();
            }
        }

        public bool SendRenewalNotice(int id, decimal amount, string templatePath)
        {
            var contract = Get(id);
            if (contract?.Tenant == null || contract.Unit?.Project == null
                || string.IsNullOrWhiteSpace(contract.Tenant.Email))
            {
                return false;
            }

            contract.ContractAmount = amount;
            var title = $"Renewal Flat Unit {contract.Unit.Name} {contract.Unit.Project.Name}";
            var body = MailService.HandleOne(FileService.ReadFile(templatePath), contract);
            if (!MailService.SendMail(contract.Tenant.Email, title, body))
            {
                return false;
            }

            SendMail(id);
            RecordEmail(contract.Id, contract.TenantId, title, body);
            return true;
        }

        public bool SendEvacuationNotice(
            int id,
            string evacuation,
            DateTime date,
            string templatePath)
        {
            var contract = Get(id);
            if (contract?.Tenant == null || string.IsNullOrWhiteSpace(contract.Tenant.Email))
            {
                return false;
            }

            const string title = "Evacuation Notes";
            var body = MailService.HandleTwo(
                FileService.ReadFile(templatePath),
                contract,
                evacuation,
                date);
            if (!MailService.SendMail(contract.Tenant.Email, title, body))
            {
                return false;
            }

            RecordEmail(contract.Id, contract.TenantId, title, body);
            return true;
        }

        public bool SendAnnouncementNotice(int id, string announcing, string templatePath)
        {
            var contract = Get(id);
            if (contract?.Tenant == null || string.IsNullOrWhiteSpace(contract.Tenant.Email))
            {
                return false;
            }

            const string title = "Announcement";
            var body = MailService.HandleThree(
                FileService.ReadFile(templatePath),
                contract,
                announcing);
            if (!MailService.SendMail(contract.Tenant.Email, title, body))
            {
                return false;
            }

            RecordEmail(contract.Id, contract.TenantId, title, body);
            return true;
        }

        private void RecordEmail(int contractId, int tenantId, string title, string body)
        {
            _unitOfWork.EmailContractHistoryRepository.Add(new EmailContractHistory
            {
                ContractId = contractId,
                TenantId = tenantId,
                Title = title,
                Mail = body
            });
            _unitOfWork.CommitChanges();
        }

        public List<CustomizeViewContractViewModel> GetAllExpContract()
        {
            return _unitOfWork.ContractRepository.GetAllExpContract()
                .Select(c => c.CustomizeContractModelToViewModel("")).ToList();
        }

        public ViewContractViewModel GetTest(int i)
        {
            var resutl = _unitOfWork.ContractRepository.Get(i);
            var resultVieModel = resutl.ContractModelToViewModel();
            resultVieModel.Payments = _unitOfWork.PaymentRepository.GetByContractId(i)
                .Select(l => l.PaymentModelToViewModel()).ToList();
            return resultVieModel;
        }

        public void Pay(ViewPaymentViewModel payment, string serverPath)
        {
            //Bill newBill = new Bill()
            //{
            //    Id = 0,
            //    PaymentId = bill.PaymentId,
            //    Payment = _unitOfWork.PaymentRepository.Get(bill.PaymentId)
            //};
            //newBill.Payment.ContractId = bill.Payment.ContractId;
            //newBill.Payment.Contract = _unitOfWork.ContractRepository.Get(newBill.Payment.ContractId);
            //switch (newBill.Payment.Contract.TypeOfPayment)
            //{
            //    case TypeOfPayment.Cheque:
            //        newBill.ChqeueId = 0;
            //        newBill.Chqeue = new Cheque()
            //        {
            //            Amount = bill.Chqeue.Amount,
            //            BankName = bill.Chqeue.BankName,
            //            ChequeNo = bill.Chqeue.ChequeNo,
            //            DateInsideAccount = bill.Chqeue.DateInsideAccount,
            //            DateOfCollect = bill.Chqeue.DateOfCollect,
            //            ReceivedDate = bill.Chqeue.ReceivedDate,
            //            BankStateAtt = AttachmentService.CheckFileAbleToSave(bill.Chqeue.BankStateAttachment)
            //                ? AttachmentService.SaveImg(bill.Chqeue.BankStateAttachment, serverPath, "Contract")
            //                : null,
            //            Id = 0,
            //            CopyAtt = AttachmentService.CheckFileAbleToSave(bill.Chqeue.CopyAttachment)
            //                ? AttachmentService.SaveImg(bill.Chqeue.CopyAttachment, serverPath, "Contract")
            //                : null,
            //            DateOfCollectAtt = AttachmentService.CheckFileAbleToSave(bill.Chqeue.DateOfCollectAttachment)
            //                ? AttachmentService.SaveImg(bill.Chqeue.DateOfCollectAttachment, serverPath, "Contract")
            //                : null
            //        };
            //        break;
            //    case TypeOfPayment.BankTransfer:
            //        newBill.TransferId = 0;
            //        newBill.Transfer = new Transfer()
            //        {
            //            Amount = bill.Transfer.Amount,
            //            Id = 0,
            //            BankStateAtt = AttachmentService.CheckFileAbleToSave(bill.Transfer.BankStateAttachment)
            //                ? AttachmentService.SaveImg(bill.Transfer.BankStateAttachment, serverPath, "Contract")
            //                : null,
            //            TransferApprovalAtt =
            //                AttachmentService.CheckFileAbleToSave(bill.Transfer.TransferApprovalAttachment)
            //                    ? AttachmentService.SaveImg(bill.Transfer.TransferApprovalAttachment, serverPath,
            //                        "Contract")
            //                    : null
            //        };
            //        break;
            //    case TypeOfPayment.Cash:
            //        newBill.CashId = 0;
            //        newBill.Cash = new Cash()
            //        {
            //            Amount = bill.Cash.Amount,
            //            Id = 0,
            //            DateInsideAccount = bill.Cash.DateInsideAccount,
            //            ReceivedDate = bill.Cash.ReceivedDate,
            //            BankStateAtt = AttachmentService.CheckFileAbleToSave(bill.Cash.BankStateAtt)
            //                ? AttachmentService.SaveImg(bill.Cash.BankStateAtt, serverPath, "Contract")
            //                : null
            //        };
            //        break;
            //}

            //_unitOfWork.BillRepository.Add(newBill);
            //_unitOfWork.CommitChanges();
            var currentPayment = _unitOfWork.PaymentRepository.Get(payment.Id);
            currentPayment.UpdatedByUser = ApplicationUserService.GetUser().Id;
            currentPayment.UpdatedDate = DateTime.Now;
            _unitOfWork.CommitChanges();
        }

        public void Case(CreateCaseContractViewModel model, string mapPath)
        {
            var contract = _unitOfWork.ContractRepository.GetContractIncludePayments(model.Id);
            if (contract != null && contract.ContractState == ContractState.New)
            {
                _unitOfWork.CaseContractRepository.Add(
                    new CaseContract()
                    {

                        Id = 0,
                        ContractId = model.ContractId,
                        ContractCasingFormAtt =
                            AttachmentService.CheckFileAbleToSave(model.ContractCasingFormAtt)
                                ? AttachmentService.SaveImg(model.ContractCasingFormAtt, mapPath,
                                    "Contract")
                                : null,
                        Date = model.Date
                    }
                );
                contract.ContractState = ContractState.Case;
                contract.UpdatedDate = DateTime.Now;
                contract.UpdatedByUser = ApplicationUserService.GetUser().Id;
                var unit = _unitOfWork.UnitRepository.Get(contract.UnitId);
                unit.State = UnitState.Vacant;
                _unitOfWork.UnitHistoryRepository.Add(new Models.Entities.UnitHistory()
                {
                    Unit = unit,
                    Id = contract.UnitId,
                    State = UnitState.Vacant,
                    Date = model.Date,
                    UnitId = contract.UnitId
                });
                var listOfPayment = _unitOfWork.PaymentRepository.GetByContractId(model.ContractId)
                    .Where(l => l.State != State.ClearPayment);
                foreach (var casePayment in listOfPayment)
                {
                    casePayment.State = State.CasePayment;
                    _unitOfWork.CommitChanges();
                }

                var list = _unitOfWork.MultiUnitRepository.GetAllUnitsByContractId(contract.Id);
                if (list.Any())
                {
                    foreach (var item in list)
                    {
                        var MultiUnit = _unitOfWork.UnitRepository.Get(item.UnitId);
                        MultiUnit.State = UnitState.Vacant;
                        _unitOfWork.UnitHistoryRepository.Add(new Models.Entities.UnitHistory()
                        {
                            Unit = MultiUnit,
                            Id = 0,
                            State = UnitState.Vacant,
                            Date = model.Date,
                            UnitId = item.UnitId
                        });
                    }

                    _unitOfWork.CommitChanges();
                }

                _unitOfWork.CommitChanges();
            }
        }

        public ViewCaseContractViewModel GetCase(int id)
        {
            return _unitOfWork.CaseContractRepository.GetByContractId(id).CaseContractModelToViewModel();
        }
    }
}
