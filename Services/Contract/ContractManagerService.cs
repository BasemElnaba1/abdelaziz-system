using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.Email;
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
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Repositories.Payment.Interfaces;

namespace HossamFullAuth.Services.Contract
{
    public class ContractManagerService : IContractManagerService
    {
        private readonly IPaymentRecordingService _paymentRecordingService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ITaxPaymentManagerService _taxPaymentManagerService;
        private readonly IFileStorageService _fileStorageService;
        private readonly ILogger<ContractManagerService> _logger;
        private readonly ICurrentUser _currentUser;
        private readonly IEmailService _emailService;
        private readonly IContractScheduleService _contractScheduleService;
        private readonly IPaymentFinancialCollectionEvaluator? _financialCollectionEvaluator;
        private string CurrentUserId => _currentUser.UserId ?? string.Empty;

        public ContractManagerService(
            IUnitOfWork unitOfWork,
            ITaxPaymentManagerService taxPaymentManagerService,
            IFileStorageService fileStorageService,
            ILogger<ContractManagerService> logger,
            ICurrentUser currentUser,
            IEmailService emailService,
            IContractScheduleService contractScheduleService,
            IPaymentFinancialCollectionEvaluator? financialCollectionEvaluator = null,
            IPaymentRecordingService? paymentRecordingService = null)
        {
            _unitOfWork = unitOfWork;
            _paymentRecordingService = paymentRecordingService ?? new PaymentRecordingService(
                unitOfWork, fileStorageService, currentUser,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<PaymentRecordingService>.Instance,
                financialCollectionEvaluator);
            _taxPaymentManagerService = taxPaymentManagerService;
            _fileStorageService = fileStorageService;
            _logger = logger;
            _currentUser = currentUser;
            _emailService = emailService;
            _contractScheduleService = contractScheduleService;
            _financialCollectionEvaluator = financialCollectionEvaluator;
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
                                    ?? (contract.UnitId > 0 ? _unitOfWork.UnitRepository.Get(contract.UnitId)?.ProjectId : null)
                                    ?? projects.FirstOrDefault()?.Id;
            if (selectedProjectId.HasValue && contract.Unit == null)
            {
                contract.Unit = new ViewUnitViewModel
                {
                    Id = contract.UnitId,
                    ProjectId = selectedProjectId.Value
                };
            }
            contract.UnitOptions = selectedProjectId.HasValue
                ? GetAllEmptyUnit(selectedProjectId.Value)
                : [];
            contract.TenantOptions = GetAllTenants();
            contract.RentInstallmentCount = Math.Max(
                contract.Payments.Count(payment => payment.Type == PaymentType.RentPayment),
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
                contract.Payments.Count(payment => payment.Type == PaymentType.RentPayment),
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
            contract.TawtheeqAtt = string.Empty;
            contract.RentInstallmentCount = Math.Max(
                contract.Payments.Count(payment => payment.Type == PaymentType.RentPayment),
                1);
            contract.NoOfPayments = contract.RentInstallmentCount;
            contract.Payments.Clear();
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
                contract.Payments.Count(payment => payment.Type == PaymentType.RentPayment),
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
            ContractPaymentScheduleSubmission schedule)
        {
            var validation = _contractScheduleService.PopulateAndValidate(
                contract,
                schedule,
                "Generate a complete payment schedule before creating the contract.",
                validateDates: true,
                roundSubmittedTax: false);
            if (validation.Count > 0)
            {
                return ContractOperationResult.Failure(validation);
            }

            var additionalUnitIds = (contract.AdditionalUnitIds ?? [])
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            var savedFiles = new List<string>();
            using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                var primaryUnit = _unitOfWork.UnitRepository.Get(contract.UnitId);
                if (primaryUnit == null || primaryUnit.IsDeleted || primaryUnit.State != UnitState.Vacant)
                {
                    transaction.Rollback();
                    return ContractOperationResult.Failure(nameof(contract.UnitId),
                        "Select an available vacant unit.");
                }

                if (additionalUnitIds.Contains(contract.UnitId))
                {
                    transaction.Rollback();
                    return ContractOperationResult.Failure(nameof(contract.AdditionalUnitIds),
                        "The primary unit cannot also be added as an additional unit.");
                }

                foreach (var extraUnitId in additionalUnitIds)
                {
                    var extraUnit = _unitOfWork.UnitRepository.Get(extraUnitId);
                    if (extraUnit == null || extraUnit.IsDeleted || extraUnit.State != UnitState.Vacant)
                    {
                        transaction.Rollback();
                        return ContractOperationResult.Failure(nameof(contract.AdditionalUnitIds),
                            "One or more selected additional units are no longer vacant.");
                    }

                    if (extraUnit.ProjectId != primaryUnit.ProjectId)
                    {
                        transaction.Rollback();
                        return ContractOperationResult.Failure(nameof(contract.AdditionalUnitIds),
                            "All units in a contract must belong to the same property.");
                    }
                }

                contract.AdditionalUnitIds = additionalUnitIds;
                var saved = CreateNew(contract, savedFiles);
                foreach (var payment in saved.Payments.Where(payment => payment.TypeOfPayment == TypeOfPayment.Cheque))
                {
                    var result = _paymentRecordingService.QueueContractChequeReceipt(
                        _unitOfWork.PaymentRepository.GetPaymnetIncludeAll(payment.Id), DateTime.Today);
                    if (!result.Succeeded)
                    {
                        transaction.Rollback();
                        Cleanup(savedFiles);
                        return ContractOperationResult.Failure(result.Errors.Select(error =>
                            new ContractOperationError(error.Field, error.Message)));
                    }
                }
                _unitOfWork.CommitChanges();
                CreateScheduledInstallmentsForContract(saved, primaryUnit.ProjectId);
                _unitOfWork.CommitChanges();
                transaction.Commit();
                return ContractOperationResult.Success(saved.Id);
            }
            catch (FileValidationException exception)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                return ContractOperationResult.Failure(string.Empty, exception.Message);
            }
            catch (Exception exception)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                _logger.LogError(exception,
                    "Contract creation rolled back for tenant {TenantId} and unit {UnitId}.",
                    contract.TenantId,
                    contract.UnitId);
                throw;
            }
        }

        public async Task<ContractOperationResult> UpdateContractAsync(
            EditContractViewModel contract,
            ContractPaymentScheduleSubmission schedule,
            CancellationToken cancellationToken = default)
        {
            var validation = _contractScheduleService.PopulateAndValidate(
                contract,
                schedule,
                "Generate a complete payment schedule before saving the contract.",
                validateDates: true,
                roundSubmittedTax: true);
            if (validation.Count > 0)
            {
                return ContractOperationResult.Failure(validation);
            }

            var savedFiles = new List<string>();
            using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                var current = _unitOfWork.ContractRepository.Get(contract.Id);
                if (current == null)
                    return ContractOperationResult.Failure(string.Empty, "This contract no longer exists.");

                var currentPayments = _unitOfWork.PaymentRepository.GetByContractId(contract.Id).ToList();
                var paymentVersions = ParsePaymentVersions(schedule, currentPayments);
                if (paymentVersions.Error != null)
                {
                    transaction.Rollback();
                    return ContractOperationResult.Failure(nameof(contract.Payments), paymentVersions.Error);
                }

                var paymentIds = currentPayments.Select(payment => payment.Id).ToArray();
                var evaluations = await FinancialEvaluator.EvaluateManyAsync(paymentIds, cancellationToken);
                var evidence = await _unitOfWork.PaymentRepository
                    .GetScheduleFinancialEvidenceAsync(paymentIds, cancellationToken);
                var installmentPaidByPaymentId = paymentIds.Length == 0
                    ? new Dictionary<int, decimal>()
                    : await _unitOfWork.Context.Set<ScheduledInstallment>()
                        .AsNoTracking()
                        .Where(i => !i.IsDeleted && i.LegacyPaymentId.HasValue && paymentIds.Contains(i.LegacyPaymentId.Value))
                        .GroupBy(i => i.LegacyPaymentId!.Value)
                        .ToDictionaryAsync(g => g.Key, g => g.Max(i => i.PaidAmount), cancellationToken);
                var chequeIds = currentPayments
                    .Where(p => p.ChqeueId.HasValue)
                    .Select(p => p.ChqeueId!.Value)
                    .Distinct()
                    .ToArray();
                var clearedChequeSettlementIds = chequeIds.Length == 0
                    ? new HashSet<int>()
                    : (await _unitOfWork.Context.Set<ChequeSettlement>()
                        .AsNoTracking()
                        .Where(s => !s.IsDeleted
                            && chequeIds.Contains(s.ChequeId)
                            && s.Status == ChequeSettlementStatus.Cleared
                            && s.Method != ChequeSettlementMethod.Redeposit)
                        .Select(s => s.ChequeId)
                        .Distinct()
                        .ToListAsync(cancellationToken))
                    .ToHashSet();

                var protection = ValidateScheduleChanges(
                    contract,
                    currentPayments,
                    evaluations,
                    evidence,
                    installmentPaidByPaymentId,
                    clearedChequeSettlementIds);
                if (protection.Error != null)
                {
                    transaction.Rollback();
                    return ContractOperationResult.Failure(nameof(contract.Payments), protection.Error);
                }

                _unitOfWork.ContractRepository.SetOriginalVersion(current, contract.Version);
                var editResult = Edit(
                    contract,
                    true,
                    savedFiles,
                    protection.MutablePaymentIds,
                    paymentVersions.Versions);
                if (!editResult.Succeeded)
                {
                    transaction.Rollback();
                    Cleanup(savedFiles);
                    return editResult;
                }
                transaction.Commit();
                return ContractOperationResult.Success(contract.Id);
            }
            catch (FileValidationException exception)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                return ContractOperationResult.Failure(string.Empty, exception.Message);
            }
            catch (DbUpdateConcurrencyException)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                return ContractOperationResult.Failure(string.Empty,
                    "The contract was changed by another user. Reload the latest data and try again.");
            }
            catch (Exception exception)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                _logger.LogError(exception,
                    "Contract update rolled back for contract {ContractId}.", contract.Id);
                throw;
            }
        }

        public async Task<ContractOperationResult> RenewContractAsync(
            CreateContractViewModel contract,
            ContractPaymentScheduleSubmission schedule)
        {
            var currentContract = Get(contract.Id);
            if (currentContract == null || currentContract.ContractState != ContractState.New)
            {
                return ContractOperationResult.Failure(string.Empty,
                    "Only an active contract can be renewed.");
            }

            var validation = _contractScheduleService.PopulateAndValidate(
                contract,
                schedule,
                "Generate a complete payment schedule before confirming renewal.",
                validateDates: false,
                roundSubmittedTax: false);
            if (validation.Count > 0)
            {
                return ContractOperationResult.Failure(validation);
            }

            var savedFiles = new List<string>();
            using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                if (!await AreAllPaymentsCollectedAsync(contract.Id))
                {
                    transaction.Rollback();
                    return ContractOperationResult.Failure(string.Empty,
                        "Contract cannot be renewed until all payments are completed.");
                }

                var saved = ReNewContract(contract, savedFiles);
                foreach (var payment in saved.Payments.Where(payment => payment.TypeOfPayment == TypeOfPayment.Cheque))
                {
                    var result = _paymentRecordingService.QueueContractChequeReceipt(
                        _unitOfWork.PaymentRepository.GetPaymnetIncludeAll(payment.Id), DateTime.Today);
                    if (!result.Succeeded)
                    {
                        transaction.Rollback();
                        Cleanup(savedFiles);
                        return ContractOperationResult.Failure(result.Errors.Select(error =>
                            new ContractOperationError(error.Field, error.Message)));
                    }
                }
                _unitOfWork.CommitChanges();
                var renewalUnit = _unitOfWork.UnitRepository.Get(saved.UnitId);
                if (renewalUnit != null)
                {
                    CreateScheduledInstallmentsForContract(saved, renewalUnit.ProjectId);
                    _unitOfWork.CommitChanges();
                }
                transaction.Commit();
                return ContractOperationResult.Success(saved.Id);
            }
            catch (FileValidationException exception)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                return ContractOperationResult.Failure(string.Empty, exception.Message);
            }
            catch (Exception exception)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                _logger.LogError(exception,
                    "Contract renewal rolled back for contract {ContractId}.", contract.Id);
                throw;
            }
        }

        public async Task<ViewContractViewModel?> GetClosableContractAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            var contract = Get(id);
            return contract != null
                   && contract.ContractState == ContractState.New
                   && await AreAllPaymentsCollectedAsync(contract.Id, cancellationToken)
                ? contract
                : null;
        }

        public async Task<CreateCloseContractViewModel?> BuildCloseContractViewModelAsync(
            int contractId,
            DateTime date,
            CancellationToken cancellationToken = default)
        {
            return await GetClosableContractAsync(contractId, cancellationToken) == null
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

        public ContractOperationResult TerminateContract(CreateTerminationViewModel termination)
        {
            var contract = GetCaseEligibleContract(termination.ContractId);
            if (contract == null)
            {
                return ContractOperationResult.Failure(string.Empty,
                    "Only an active contract can be terminated.");
            }

            termination.Contract = contract;
            if (termination.Date.Date <= contract.StartDate.Date || termination.Date.Date > contract.EndDate.Date)
            {
                return ContractOperationResult.Failure(nameof(termination.Date),
                    "Termination date must be after the contract start date and within the active contract period.");
            }

            var savedFiles = new List<string>();
            using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                Terminate(termination, savedFiles);
                transaction.Commit();
                return ContractOperationResult.Success(contract.Id);
            }
            catch (FileValidationException exception)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                return ContractOperationResult.Failure(string.Empty, exception.Message);
            }
            catch (Exception exception)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                _logger.LogError(exception,
                    "Contract termination rolled back for contract {ContractId}.",
                    termination.ContractId);
                throw;
            }
        }

        public async Task<ContractOperationResult> CloseContractAsync(
            CreateCloseContractViewModel closeContract,
            string serverPath,
            CancellationToken cancellationToken = default)
        {
            await using var transaction = await _unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var contract = Get(closeContract.ContractId);
                if (contract == null || contract.ContractState != ContractState.New)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return ContractOperationResult.Failure(string.Empty,
                        "Only an active contract can be closed.");
                }

                var evaluations = await EvaluateContractPaymentsAsync(
                    closeContract.ContractId,
                    dueThrough: null,
                    cancellationToken);
                if (evaluations.Any(evaluation =>
                        evaluation.Status == FinancialCollectionStatus.ReviewRequired))
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return ContractOperationResult.Failure(string.Empty,
                        "Financial state requires review before this contract can be closed.");
                }
                if (evaluations.Any(evaluation => !evaluation.IsCollected))
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return ContractOperationResult.Failure(string.Empty,
                        "All contract payments must be financially collected before closing.");
                }

                CloseCore(closeContract, serverPath);
                transaction.Commit();
                return ContractOperationResult.Success(closeContract.ContractId);
            }
            catch (Exception exception)
            {
                transaction.Rollback();
                _logger.LogError(exception,
                    "Contract closure rolled back for contract {ContractId}.",
                    closeContract.ContractId);
                throw;
            }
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

            using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                Case(caseContract, serverPath);
                transaction.Commit();
                return ContractOperationResult.Success(caseContract.ContractId);
            }
            catch (Exception exception)
            {
                transaction.Rollback();
                _logger.LogError(exception,
                    "Contract case transition rolled back for contract {ContractId}.",
                    caseContract.ContractId);
                throw;
            }
        }

        private void PrepareNewContractGraph(Models.Entities.Contract contract)
        {
            var userId = CurrentUserId;
            contract.CreatedByUser = userId;
            contract.UpdatedByUser = userId;
            contract.Notes = contract.Notes?.Trim() ?? string.Empty;
            contract.TawtheeqNo = contract.TawtheeqNo?.Trim() ?? string.Empty;
            contract.SignAtt ??= string.Empty;
            contract.TawtheeqAtt ??= string.Empty;
            contract.InvoiceNo ??= string.Empty;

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
                payment.Notes = payment.Notes?.Trim() ?? string.Empty;
                payment.ScheduledChequeBankName = payment.ScheduledChequeBankName?.Trim() ?? string.Empty;
                payment.ScheduledChequeNumber = payment.ScheduledChequeNumber?.Trim() ?? string.Empty;
                payment.ScheduledTransferReference = payment.ScheduledTransferReference?.Trim() ?? string.Empty;
                if (payment.Cash != null)
                {
                    Stamp(payment.Cash, userId);
                    payment.Cash.BankStateAtt ??= string.Empty;
                    payment.Cash.DepositRecAtt ??= string.Empty;
                }
                if (payment.Chqeue != null)
                {
                    Stamp(payment.Chqeue, userId);
                    payment.Chqeue.BankName = payment.Chqeue.BankName?.Trim() ?? string.Empty;
                    payment.Chqeue.ChequeNo = payment.Chqeue.ChequeNo?.Trim() ?? string.Empty;
                    payment.Chqeue.CopyAtt ??= string.Empty;
                    payment.Chqeue.DateOfCollectAtt ??= string.Empty;
                    payment.Chqeue.BankStateAtt ??= string.Empty;
                    payment.Chqeue.ReturnProofAtt ??= string.Empty;
                    payment.Chqeue.ReturnReason ??= string.Empty;
                    payment.Chqeue.ReturnNotes ??= string.Empty;
                }
                if (payment.Transfer != null)
                {
                    Stamp(payment.Transfer, userId);
                    payment.Transfer.ReferenceNumber = payment.Transfer.ReferenceNumber?.Trim() ?? string.Empty;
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
        private ViewContractViewModel CreateNew(
            CreateContractViewModel newContract,
            ICollection<string> savedFiles)
        {
            newContract.Tenant = _unitOfWork.TenantRepository
                .GetIncludeIdeIdentificationsAndContracts(newContract.TenantId).TenantModelToViewModel();
            newContract.Unit = _unitOfWork.UnitRepository.Get(newContract.UnitId).UnitModelToViewModel();
            newContract.ContractState = ContractState.New;
            switch (newContract.Deposit.DepositType)
            {
                case DepositType.Cash:
                    newContract.Deposit.Cash.BankState = SaveOptional(
                        newContract.Deposit.Cash.BankStateAtt,
                        null,
                        savedFiles);
                    break;
                case DepositType.Cheque:
                    newContract.Deposit.Cheque.CopyAtt = SaveOptional(
                        newContract.Deposit.Cheque.CopyAttachment,
                        null,
                        savedFiles);
                    break;
            }

            newContract.Id = 0;

            var resultContract = newContract.ContractViewModelToModel();
            resultContract.SignAtt = SaveOptional(newContract.SignAttachment, newContract.SignAtt, savedFiles);
            resultContract.TawtheeqAtt = SaveOptional(
                newContract.TawtheeqAttachment,
                newContract.TawtheeqAtt,
                savedFiles);
            var paymnets = new List<Models.Entities.Payment>();
            foreach (var p in newContract.Payments)
            {
                paymnets.Add(new Models.Entities.Payment()
                {
                    ScheduledChequeBankName = p.ScheduledChequeBankName?.Trim() ?? string.Empty,
                    ScheduledChequeNumber = p.ScheduledChequeNumber?.Trim() ?? string.Empty,
                    ScheduledTransferReference = p.ScheduledTransferReference?.Trim() ?? string.Empty,
                    Notes = p.Notes?.Trim() ?? string.Empty,
                    Amount = p.Amount,
                    Date = p.Date,
                    ObligationPeriodStart = p.ObligationPeriodStart ?? p.Date.Date,
                    ObligationPeriodEnd = p.ObligationPeriodEnd ?? p.Date.Date,
                    WorkflowGeneration = PaymentWorkflowGeneration.V2,
                    State = State.PendingPayment,
                    Type = p.Type,
                    TypeOfPayment = p.TypeOfPayment,
                    Id = 0
                });
            }

            resultContract.Payments = paymnets;
            resultContract.InvoiceNo = CreateInvoiceNo(DateTime.Now);
            PrepareNewContractGraph(resultContract);
            var tempContract = _unitOfWork.ContractRepository.Add(resultContract);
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
            history.CreatedByUser = CurrentUserId;
            history.UpdatedByUser = CurrentUserId;
            _unitOfWork.UnitHistoryRepository.Add(history);

            // Generates the contract/payment identities before tax aggregation.
            _unitOfWork.CommitChanges();

            var additionalUnitIds = (newContract.AdditionalUnitIds ?? [])
                .Where(id => id > 0 && id != newContract.UnitId)
                .Distinct()
                .ToList();
            if (additionalUnitIds.Count > 0)
            {
                foreach (var extraUnitId in additionalUnitIds)
                {
                    var extraUnit = _unitOfWork.UnitRepository.Get(extraUnitId);
                    if (extraUnit == null || extraUnit.IsDeleted) continue;

                    extraUnit.State = UnitState.Occupied;
                    var extraHistory = new Models.Entities.UnitHistory()
                    {
                        Id = 0,
                        UnitId = extraUnit.Id,
                        Unit = extraUnit,
                        Date = newContract.StartDate,
                        State = UnitState.Occupied,
                        CreatedByUser = CurrentUserId,
                        UpdatedByUser = CurrentUserId
                    };
                    _unitOfWork.UnitHistoryRepository.Add(extraHistory);
                    _unitOfWork.MultiUnitRepository.Add(new Models.Entities.MultiUnit()
                    {
                        Id = 0,
                        ContractId = tempContract.Id,
                        UnitId = extraUnit.Id,
                        CreatedByUser = CurrentUserId,
                        UpdatedByUser = CurrentUserId
                    });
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

        private ViewContractViewModel ReNewContract(
            CreateContractViewModel newContract,
            ICollection<string> savedFiles)
        {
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
            resultContract.SignAtt = SaveOptional(newContract.SignAttachment, newContract.SignAtt, savedFiles);
            resultContract.TawtheeqAtt = SaveOptional(
                newContract.TawtheeqAttachment,
                newContract.TawtheeqAtt,
                savedFiles);
            // resultContract.TawtheeqAtt = oldContract.TawtheeqAtt;
            var paymnets = new List<Models.Entities.Payment>();
            foreach (var p in newContract.Payments)
            {
                paymnets.Add(new Models.Entities.Payment()
                {
                    ScheduledChequeBankName = p.ScheduledChequeBankName?.Trim() ?? string.Empty,
                    ScheduledChequeNumber = p.ScheduledChequeNumber?.Trim() ?? string.Empty,
                    ScheduledTransferReference = p.ScheduledTransferReference?.Trim() ?? string.Empty,
                    Notes = p.Notes?.Trim() ?? string.Empty,
                    Amount = p.Amount,
                    Date = p.Date,
                    ObligationPeriodStart = p.ObligationPeriodStart ?? p.Date.Date,
                    ObligationPeriodEnd = p.ObligationPeriodEnd ?? p.Date.Date,
                    WorkflowGeneration = PaymentWorkflowGeneration.V2,
                    State = State.PendingPayment,
                    Type = p.Type,
                    TypeOfPayment = p.TypeOfPayment,
                    Id = 0
                });
            }

            resultContract.Payments = paymnets;
            resultContract.InvoiceNo = CreateInvoiceNo(DateTime.Now);
            PrepareNewContractGraph(resultContract);
            var tempContract = _unitOfWork.ContractRepository.Add(resultContract);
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
            renewalHistory.CreatedByUser = CurrentUserId;
            renewalHistory.UpdatedByUser = CurrentUserId;
            _unitOfWork.UnitHistoryRepository.Add(renewalHistory);

            // MultiUnit rows need the database-generated new contract identity.
            _unitOfWork.CommitChanges();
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
                    multiUnitHistory.CreatedByUser = CurrentUserId;
                    multiUnitHistory.UpdatedByUser = CurrentUserId;
                    _unitOfWork.UnitHistoryRepository.Add(multiUnitHistory);
                }

                foreach (var item in list)
                {
                    _unitOfWork.MultiUnitRepository.Add(new Models.Entities.MultiUnit()
                    {
                        Id = 0,
                        UnitId = item.UnitId,
                        ContractId = tempContract.Id,
                        CreatedByUser = CurrentUserId,
                        UpdatedByUser = CurrentUserId
                    });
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

        public ContractOperationResult AddNote(int contractId, string? note)
        {
            if (string.IsNullOrWhiteSpace(note))
                return ContractOperationResult.Failure("NewNote", "Enter a note before saving.");

            var contract = _unitOfWork.ContractRepository.Get(contractId);
            if (contract == null || contract.IsDeleted)
                return ContractOperationResult.Failure("NewNote", "Contract was not found.");

            var entry = note.Trim();
            contract.Notes = string.IsNullOrWhiteSpace(contract.Notes)
                ? entry
                : contract.Notes.TrimEnd() + Environment.NewLine + Environment.NewLine + entry;
            try
            {
                _unitOfWork.CommitChanges();
                return ContractOperationResult.Success(contractId);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ContractOperationResult.Failure("NewNote",
                    "The contract changed while saving. Reload the contract and add your note again.");
            }
        }

        public void EditNotes(EditContractNotesViewModel notes)
        {
            var currentContract = _unitOfWork.ContractRepository.Get(notes.Id);
            if (currentContract != null)
            {

                currentContract.Notes = notes.Notes?.Trim() ?? string.Empty;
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
        private ContractOperationResult Edit(
            EditContractViewModel contract,
            bool flage,
            ICollection<string> savedFiles,
            IReadOnlySet<int> mutablePaymentIds,
            IReadOnlyDictionary<int, Guid> paymentVersions)
        {
            var currentContract =
                _unitOfWork.ContractRepository
                    .GetContractIncludeDepositAndTenantAndUnitAndPaymentsAndProjectOfUnitAndTenantIdentification(
                        contract.Id);
            currentContract.Payments = _unitOfWork.PaymentRepository.GetByContractId(contract.Id);
            currentContract.CreateContractDate = contract.CreateDate;
            currentContract.StartDate = contract.StartDate;
            currentContract.EndDate = contract.EndDate;
            currentContract.Notes = contract.Notes?.Trim() ?? string.Empty;
            currentContract.HossamFullAuthTaxes = contract.HossamFullAuthTaxes;
            currentContract.TenantId = contract.TenantId;
            currentContract.ContractAmount = contract.ContractAmount;
            currentContract.TawtheeqNo = contract.TawtheeqNo?.Trim() ?? string.Empty;
            currentContract.NoOfPayments = contract.NoOfPayments;
            currentContract.TypeOfPayment = contract.TypeOfPayment;
            currentContract.ContractState = currentContract.ContractState;
            currentContract.InvoiceNo = currentContract.InvoiceNo ?? string.Empty;
            currentContract.DepositId = currentContract.DepositId;
            currentContract.SignAtt = SaveOptional(
                contract.SignAttachment,
                contract.SignAtt ?? currentContract.SignAtt,
                savedFiles);
            currentContract.TawtheeqAtt = SaveOptional(
                contract.TawtheeqAttachment,
                contract.TawtheeqAtt ?? currentContract.TawtheeqAtt,
                savedFiles);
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
                currentContract.UnitId = contract.UnitId;
            }
            else
            {
                currentContract.UnitId = currentContract.UnitId;
            }

            _unitOfWork.ContractRepository.Edit(currentContract);
            //Payments 
            return ApplyValidatedContractPayments(
                contract.Payments,
                currentContract.Payments,
                contract.TypeOfPayment,
                mutablePaymentIds,
                paymentVersions,
                contract.Id);
        }

        private DepositType CheckDepositType(int depositId)
        {
            return _unitOfWork.DepositRepository.Get(depositId).DepositType;
        }

        public void EditDeposit(EditContractViewModel editContract, string serverPath)
        {
            var savedFiles = new List<string>();
            using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                EditDepositCore(editContract, savedFiles);
                transaction.Commit();
            }
            catch (Exception exception)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                _logger.LogError(exception,
                    "Contract deposit conversion rolled back for deposit {DepositId}",
                    editContract.DepositId);
                throw;
            }
        }

        private void EditDepositCore(
            EditContractViewModel editContract,
            ICollection<string> savedFiles)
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
                        currentDeposit.Cash.BankStateAtt = SaveOptional(
                            editContract.Deposit.Cash.BankStateAtt,
                            editContract.Deposit.Cash.BankState,
                            savedFiles);
                        currentDeposit.Cash.UpdatedDate = DateTime.Now;
                        break;
                    case DepositType.Cheque:
                        currentDeposit.Cheque.BankName = editContract.Deposit.Cheque.BankName;
                        currentDeposit.Cheque.ChequeNo = editContract.Deposit.Cheque.ChequeNo;
                        currentDeposit.Cheque.ReceivedDate = editContract.Deposit.Cheque.ReceivedDate;
                        currentDeposit.Cheque.Amount = editContract.Deposit.Cheque.Amount;
                        currentDeposit.Cheque.CopyAtt = SaveOptional(
                            editContract.Deposit.Cheque.CopyAttachment,
                            editContract.Deposit.Cheque.CopyAtt,
                            savedFiles);
                        currentDeposit.Cheque.DateOfCollectAtt = SaveOptional(
                            editContract.Deposit.Cheque.DateOfCollectAttachment,
                            editContract.Deposit.Cheque.DateOfCollectAtt,
                            savedFiles);
                        currentDeposit.Cheque.BankStateAtt = SaveOptional(
                            editContract.Deposit.Cheque.BankStateAttachment,
                            editContract.Deposit.Cheque.BankStateAtt,
                            savedFiles);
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
                        _unitOfWork.CashRepository.SoftDelete(currentDeposit.Cash.Id);
                        break;
                    case DepositType.Cheque:
                        _unitOfWork.ChequeRepository.SoftDelete(currentDeposit.Cheque.Id);
                        break;
                    case DepositType.ChequeWithOutDate:
                        _unitOfWork.ChequeWithOutDateRepository.SoftDelete(currentDeposit.ChequeWithOutDate.Id);
                        break;

                }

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
                            BankStateAtt = SaveOptional(
                                editContract.Deposit.Cash.BankStateAtt,
                                editContract.Deposit.Cash.BankState,
                                savedFiles),
                        });
                        _unitOfWork.CommitChanges();
                        ClearDepositMethods(currentDeposit);
                        currentDeposit.DepositType = DepositType.Cash;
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
                            Amount = editContract.Deposit.Cheque.Amount,
                            CopyAtt = SaveOptional(
                                editContract.Deposit.Cheque.CopyAttachment,
                                editContract.Deposit.Cheque.CopyAtt,
                                savedFiles),
                            DateOfCollectAtt = SaveOptional(
                                editContract.Deposit.Cheque.DateOfCollectAttachment,
                                editContract.Deposit.Cheque.DateOfCollectAtt,
                                savedFiles),
                            BankStateAtt = SaveOptional(
                                editContract.Deposit.Cheque.BankStateAttachment,
                                editContract.Deposit.Cheque.BankStateAtt,
                                savedFiles)
                        });
                        _unitOfWork.CommitChanges();
                        ClearDepositMethods(currentDeposit);
                        currentDeposit.DepositType = DepositType.Cheque;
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
                        ClearDepositMethods(currentDeposit);
                        currentDeposit.DepositType = DepositType.ChequeWithOutDate;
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
                var activePayments = result.Payments.Where(l => !l.IsDeleted).ToList();
                var activePaymentIds = activePayments.Select(p => p.Id).ToArray();
                var installmentPaidByPaymentId = activePaymentIds.Length == 0
                    ? new Dictionary<int, decimal>()
                    : _unitOfWork.Context.Set<ScheduledInstallment>()
                        .AsNoTracking()
                        .Where(i => !i.IsDeleted && i.LegacyPaymentId.HasValue && activePaymentIds.Contains(i.LegacyPaymentId.Value))
                        .GroupBy(i => i.LegacyPaymentId!.Value)
                        .ToDictionary(g => g.Key, g => g.Max(i => i.PaidAmount));

                var activeChequeIds = activePayments
                    .Where(p => p.ChqeueId.HasValue)
                    .Select(p => p.ChqeueId!.Value)
                    .Distinct()
                    .ToArray();
                var clearedChequeSettlementIds = activeChequeIds.Length == 0
                    ? new HashSet<int>()
                    : _unitOfWork.Context.Set<ChequeSettlement>()
                        .AsNoTracking()
                        .Where(s => !s.IsDeleted
                            && activeChequeIds.Contains(s.ChequeId)
                            && s.Status == ChequeSettlementStatus.Cleared
                            && s.Method != ChequeSettlementMethod.Redeposit)
                        .Select(s => s.ChequeId)
                        .Distinct()
                        .ToHashSet();

                foreach (var payment in activePayments)
                {
                    var mappedPayment = payment.PaymentModelToViewModel();
                    switch (payment.TypeOfPayment)
                    {
                        case TypeOfPayment.Cash:
                            mappedPayment.Cash = payment.Cash?.CashModelToViewModel();
                            break;
                        case TypeOfPayment.BankTransfer:
                            mappedPayment.Transfer = payment.Transfer?.TransferModelToViewModel();
                            break;
                        case TypeOfPayment.Cheque:
                            mappedPayment.Chqeue = payment.Chqeue?.ChequeModelToViewModel();
                            break;
                    }
                    installmentPaidByPaymentId.TryGetValue(payment.Id, out var paidAmount);
                    var hasClearedSettlements = payment.ChqeueId.HasValue
                        && clearedChequeSettlementIds.Contains(payment.ChqeueId.Value);
                    var mutability = PaymentMethodMutabilityGuard.Evaluate(
                        payment,
                        installmentPaidAmount: paidAmount,
                        hasClearedChequeSettlements: hasClearedSettlements);
                    var isLegacyEvidenceLocked = payment.WorkflowGeneration != PaymentWorkflowGeneration.V2
                        && (payment.CashId.HasValue || payment.TransferId.HasValue || payment.ChqeueId.HasValue);
                    mappedPayment.CanSwitchMethod = mutability.CanSwitchMethod && !isLegacyEvidenceLocked;
                    mappedPayment.IsMethodHardLocked = mutability.IsHardLocked;
                    mappedPayment.MethodLockReason = isLegacyEvidenceLocked && mutability.CanSwitchMethod
                        ? "This payment requires financial reconciliation and cannot be modified through Contract editing."
                        : mutability.Reason;
                    temp.Payments.Add(mappedPayment);
                }

                    var activeCase = _unitOfWork.Context.Set<LegalCase>()
                        .AsNoTracking()
                        .Where(lc => !lc.IsDeleted && lc.ContractId == result.Id)
                        .OrderByDescending(lc => lc.Id)
                        .Select(lc => new { lc.Id, lc.CaseNumber, lc.Status })
                        .FirstOrDefault();
                    if (activeCase != null)
                    {
                        temp.ActiveLegalCaseId = activeCase.Id;
                        temp.ActiveLegalCaseNumber = string.IsNullOrWhiteSpace(activeCase.CaseNumber)
                            ? $"Case #{activeCase.Id}"
                            : activeCase.CaseNumber;
                        temp.ActiveLegalCaseStatus = activeCase.Status;
                    }

                    var caseNumbersById = _unitOfWork.Context.Set<LegalCase>()
                        .AsNoTracking()
                        .Where(lc => !lc.IsDeleted && lc.ContractId == result.Id)
                        .ToDictionary(
                            lc => lc.Id,
                            lc => string.IsNullOrWhiteSpace(lc.CaseNumber) ? $"Case #{lc.Id}" : lc.CaseNumber);

                    foreach (var mappedPayment in temp.Payments)
                    {
                        if (mappedPayment.LegalCaseId.HasValue
                            && caseNumbersById.TryGetValue(mappedPayment.LegalCaseId.Value, out var lcNum))
                        {
                            mappedPayment.LegalCaseNumber = lcNum;
                        }
                    }

                    temp.RemainingDays = temp.ContractState == ContractState.New
                        ? Math.Max((temp.EndDate - DateTime.Today).Days, 0)
                        : 0;

                temp.AdditionalUnits = _unitOfWork.MultiUnitRepository
                    .GetAllUnitsByContractId(id)
                    .Where(item => !item.IsDeleted && item.Unit != null && !item.Unit.IsDeleted)
                    .Select(item =>
                    {
                        var mappedUnit = item.Unit.UnitModelToViewModel();
                        if (item.Unit.Project != null)
                        {
                            mappedUnit.Project = item.Unit.Project.ProjectModelToViewModel();
                        }
                        return mappedUnit;
                    })
                    .ToList();
                temp.AdditionalUnitIds = temp.AdditionalUnits.Select(unit => unit.Id).ToList();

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

        private void Terminate(
            CreateTerminationViewModel terminationViewModel,
            ICollection<string> savedFiles)
        {
            var currentUserId = CurrentUserId;
            var tempContract =
                _unitOfWork.ContractRepository.GetContractIncludePayments(terminationViewModel.ContractId);
            if (tempContract == null) return;

            tempContract.Payments =
                _unitOfWork.PaymentRepository.GetByContractIdRentPaymnet(terminationViewModel.ContractId);
            if (tempContract.Payments.Any(payment => payment.State == State.BouncePayment)) return;

            terminationViewModel.ADDC = SaveOptional(
                terminationViewModel.ADDCAttachment,
                string.Empty,
                savedFiles);
            terminationViewModel.Letter = SaveOptional(
                terminationViewModel.LetterAttachment,
                string.Empty,
                savedFiles);
            terminationViewModel.PaymentApproval = SaveOptional(
                terminationViewModel.PaymentApprovalAttachment,
                string.Empty,
                savedFiles);
            terminationViewModel.Tawtheeq = SaveOptional(
                terminationViewModel.TawtheeqAttachment,
                string.Empty,
                savedFiles);
            terminationViewModel.Contract = tempContract.ContractModelToViewModel();
            var termination = terminationViewModel.TerminationViewModelToModel();
            termination.CreatedByUser = currentUserId;
            termination.UpdatedByUser = currentUserId;
            termination.TerminationDetails = termination.TerminationDetails?.Trim() ?? string.Empty;
            termination.AddcAtt ??= string.Empty;
            termination.LetterAtt ??= string.Empty;
            termination.PaymentApprovalAtt ??= string.Empty;
            termination.TawtheeqAtt ??= string.Empty;
            termination.Refunds = new List<Refunds>();
            termination.Id = 0;
            _unitOfWork.TerminationRepository.Add(termination);

            var terminationDate = terminationViewModel.Date.Date;
            var contractDays = (decimal)tempContract.EndDate.Subtract(tempContract.StartDate).TotalDays;
            var amountPerDay = tempContract.ContractAmount / contractDays;
            var terminationAmount = amountPerDay
                                    * (decimal)terminationDate.Subtract(tempContract.StartDate.Date).TotalDays;
            var scheduledThroughTermination = tempContract.Payments
                .Where(payment => payment.Date.Date <= terminationDate)
                .Sum(payment => payment.Amount);
            var adjustmentAmount = terminationAmount - scheduledThroughTermination;

            if (adjustmentAmount > 0)
            {
                // A termination adjustment is a new V2 obligation. It is not collection
                // evidence and therefore starts Pending with no method-specific record.
                _unitOfWork.PaymentRepository.Add(new Models.Entities.Payment
                {
                    Amount = adjustmentAmount,
                    ContractId = tempContract.Id,
                    Date = terminationDate,
                    ObligationPeriodStart = tempContract.StartDate.Date,
                    ObligationPeriodEnd = terminationDate,
                    TypeOfPayment = tempContract.TypeOfPayment,
                    WorkflowGeneration = PaymentWorkflowGeneration.V2,
                    State = State.PendingPayment,
                    Type = PaymentType.RentPayment,
                    ScheduledChequeBankName = string.Empty,
                    ScheduledChequeNumber = string.Empty,
                    ScheduledTransferReference = string.Empty,
                    Notes = "Termination adjustment obligation",
                    CreatedByUser = currentUserId,
                    UpdatedByUser = currentUserId
                });
            }
            else if (adjustmentAmount < 0)
            {
                AddTerminationAdjustment(
                    termination,
                    -adjustmentAmount,
                    terminationDate,
                    currentUserId);
            }

            foreach (var payment in tempContract.Payments.Where(payment => payment.Date.Date > terminationDate))
            {
                // Only an unrecorded future obligation can be removed here. A Payment
                // with method evidence or a terminal state is historical financial data
                // and must remain untouched for a dedicated adjustment workflow.
                if (payment.State == State.PendingPayment
                    && !payment.CashId.HasValue
                    && !payment.TransferId.HasValue
                    && !payment.ChqeueId.HasValue)
                {
                    _unitOfWork.PaymentRepository.SoftDelete(payment.Id);
                }
            }

            tempContract.ContractAmount = terminationAmount;
            tempContract.EndDate = terminationDate;
            tempContract.ContractState = ContractState.Terminate;
            tempContract.Notes ??= string.Empty;
            tempContract.TawtheeqNo ??= string.Empty;
            tempContract.UpdatedDate = DateTime.Now;
            tempContract.UpdatedByUser = currentUserId;

            MarkContractUnitsVacant(tempContract, terminationViewModel, currentUserId);
            _unitOfWork.CommitChanges();
        }

        private static void AddTerminationAdjustment(
            Termination termination,
            decimal amount,
            DateTime date,
            string currentUserId)
        {
            if (amount <= 0) return;

            termination.Refunds.Add(new Refunds
            {
                Amount = amount,
                Date = date,
                Type = PaymentType.RentPayment,
                CreatedByUser = currentUserId,
                UpdatedByUser = currentUserId
            });
        }

        private void MarkContractUnitsVacant(
            Models.Entities.Contract contract,
            CreateTerminationViewModel terminationViewModel,
            string currentUserId)
        {
            var unit = _unitOfWork.UnitRepository.Get(terminationViewModel.Contract!.UnitId)
                       ?? throw new InvalidOperationException("The contract unit no longer exists.");
            unit.State = UnitState.Vacant;
            _unitOfWork.UnitHistoryRepository.Add(new Models.Entities.UnitHistory
            {
                Unit = unit,
                State = UnitState.Vacant,
                Date = terminationViewModel.Date,
                UnitId = terminationViewModel.Contract.UnitId,
                CreatedByUser = currentUserId,
                UpdatedByUser = currentUserId
            });

            foreach (var item in _unitOfWork.MultiUnitRepository.GetAllUnitsByContractId(contract.Id))
            {
                var additionalUnit = _unitOfWork.UnitRepository.Get(item.UnitId)
                                     ?? throw new InvalidOperationException(
                                         $"Contract unit {item.UnitId} no longer exists.");
                additionalUnit.State = UnitState.Vacant;
                _unitOfWork.UnitHistoryRepository.Add(new Models.Entities.UnitHistory
                {
                    Unit = additionalUnit,
                    State = UnitState.Vacant,
                    Date = terminationViewModel.Date,
                    UnitId = item.UnitId,
                    CreatedByUser = currentUserId,
                    UpdatedByUser = currentUserId
                });
            }
        }

        private void Terminate(int contractId)
        {
            var payments = _unitOfWork.PaymentRepository.GetByContractId(contractId);
            foreach (var payment in payments)
            {
                if (payment.Date > DateTime.Now)
                {
                    _unitOfWork.PaymentRepository.SoftDelete(payment.Id);
                }
            }

            _unitOfWork.CommitChanges();
        }

        public async Task<bool> ArePaymentsDueThroughCollectedAsync(
            int contractId,
            DateTime dueThrough,
            CancellationToken cancellationToken = default)
        {
            var evaluations = await EvaluateContractPaymentsAsync(
                contractId,
                dueThrough.Date,
                cancellationToken);
            return evaluations.All(evaluation => evaluation.IsCollected);
        }

        public async Task<bool> AreAllPaymentsCollectedAsync(
            int contractId,
            CancellationToken cancellationToken = default)
        {
            var evaluations = await EvaluateContractPaymentsAsync(
                contractId,
                dueThrough: null,
                cancellationToken);
            return evaluations.All(evaluation => evaluation.IsCollected);
        }

        private async Task<IReadOnlyList<FinancialCollectionEvaluation>> EvaluateContractPaymentsAsync(
            int contractId,
            DateTime? dueThrough,
            CancellationToken cancellationToken)
        {
            var paymentIds = _unitOfWork.PaymentRepository.GetByContractId(contractId)
                .Where(payment => !dueThrough.HasValue || payment.Date.Date <= dueThrough.Value.Date)
                .Select(payment => payment.Id)
                .ToArray();
            var evaluations = await FinancialEvaluator.EvaluateManyAsync(paymentIds, cancellationToken);
            return paymentIds.Select(paymentId => evaluations.TryGetValue(paymentId, out var evaluation)
                    ? evaluation
                    : new FinancialCollectionEvaluation(
                        paymentId,
                        FinancialCollectionStatus.ReviewRequired,
                        "PAYMENT_EVALUATION_MISSING",
                        "Financial state requires review before this operation can continue."))
                .ToList();
        }

        private void CloseCore(CreateCloseContractViewModel closeContract, string serverPath)
        {
            var contract = _unitOfWork.ContractRepository.GetContractIncludePayments(closeContract.ContractId);
            if (contract != null && contract.ContractState == ContractState.New)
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
                contract.UpdatedByUser = CurrentUserId;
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

                }

                _unitOfWork.CommitChanges();
            }
        }

        private IPaymentFinancialCollectionEvaluator FinancialEvaluator =>
            _financialCollectionEvaluator
            ?? throw new InvalidOperationException(
                "Financial collection evaluation is required for operational Contract decisions.");

        private static PaymentVersionValidation ParsePaymentVersions(
            ContractPaymentScheduleSubmission schedule,
            IReadOnlyCollection<Models.Entities.Payment> currentPayments)
        {
            if (currentPayments.Count == 0)
                return new PaymentVersionValidation(new Dictionary<int, Guid>());

            var ids = schedule.ExistingPaymentIds ?? [];
            var versions = schedule.ExistingPaymentVersions ?? [];
            if (ids.Count != currentPayments.Count || versions.Count != currentPayments.Count)
                return PaymentVersionValidation.Stale();

            var parsed = new Dictionary<int, Guid>();
            for (var index = 0; index < ids.Count; index++)
            {
                if (!int.TryParse(ids[index], out var paymentId)
                    || paymentId <= 0
                    || !Guid.TryParse(versions[index], out var version)
                    || version == Guid.Empty
                    || !parsed.TryAdd(paymentId, version))
                {
                    return PaymentVersionValidation.Stale();
                }
            }

            if (currentPayments.Any(payment =>
                    !parsed.TryGetValue(payment.Id, out var submittedVersion)
                    || submittedVersion != payment.Version))
            {
                return PaymentVersionValidation.Stale();
            }

            return new PaymentVersionValidation(parsed);
        }

        private static ScheduleProtectionValidation ValidateScheduleChanges(
            EditContractViewModel contract,
            IReadOnlyCollection<Models.Entities.Payment> currentPayments,
            IReadOnlyDictionary<int, FinancialCollectionEvaluation> evaluations,
            IReadOnlyDictionary<int, PaymentScheduleFinancialEvidence> evidence,
            IReadOnlyDictionary<int, decimal> installmentPaidByPaymentId,
            IReadOnlySet<int> clearedChequeSettlementIds)
        {
            var submittedExisting = contract.Payments.Where(payment => payment.Id > 0).ToList();
            if (submittedExisting.GroupBy(payment => payment.Id).Any(group => group.Count() != 1)
                || submittedExisting.Any(payment => currentPayments.All(current => current.Id != payment.Id)))
            {
                return ScheduleProtectionValidation.Failure(
                    "The payment schedule is stale or contains invalid rows. Reload the contract and try again.");
            }

            var submittedById = submittedExisting.ToDictionary(payment => payment.Id);
            var mutableIds = new HashSet<int>();
            foreach (var current in currentPayments)
            {
                submittedById.TryGetValue(current.Id, out var submitted);
                var currentBank = (current.Chqeue != null && !current.Chqeue.IsDeleted
                    ? current.Chqeue.BankName
                    : current.ScheduledChequeBankName)?.Trim() ?? string.Empty;
                var currentChequeNo = (current.Chqeue != null && !current.Chqeue.IsDeleted
                    ? current.Chqeue.ChequeNo
                    : current.ScheduledChequeNumber)?.Trim() ?? string.Empty;
                var currentTransferRef = current.ScheduledTransferReference?.Trim() ?? string.Empty;
                var submittedBank = submitted?.ScheduledChequeBankName?.Trim() ?? string.Empty;
                var submittedChequeNo = submitted?.ScheduledChequeNumber?.Trim() ?? string.Empty;
                var submittedTransferRef = submitted?.ScheduledTransferReference?.Trim() ?? string.Empty;

                var isCurrentChequeEditableDetails = !current.ChqeueId.HasValue
                    || (current.Chqeue != null && !current.Chqeue.IsDeleted
                        && ((current.Chqeue.Status == ChequeStatus.Received && !current.Chqeue.ChequeBankBatchId.HasValue)
                            || (current.Chqeue.Status == ChequeStatus.Returned && current.State == State.BouncePayment)));

                var requestedChange = submitted == null
                                      || current.Amount != submitted.Amount
                                      || current.Date.Date != submitted.Date.Date
                                      || current.Type != submitted.Type
                                      || current.TypeOfPayment != submitted.TypeOfPayment
                                      || (isCurrentChequeEditableDetails
                                          && (currentBank != submittedBank || currentChequeNo != submittedChequeNo))
                                      || (!current.TransferId.HasValue
                                          && currentTransferRef != submittedTransferRef);
                if (!requestedChange)
                    continue;

                var evaluation = evaluations.TryGetValue(current.Id, out var evaluated)
                    ? evaluated
                    : new FinancialCollectionEvaluation(
                        current.Id,
                        FinancialCollectionStatus.ReviewRequired,
                        "PAYMENT_EVALUATION_MISSING",
                        "Financial state requires review before this operation can continue.");
                var persistedEvidence = evidence.GetValueOrDefault(current.Id);
                installmentPaidByPaymentId.TryGetValue(current.Id, out var installmentPaidAmount);
                var hasClearedChequeSettlements = current.ChqeueId.HasValue
                    && clearedChequeSettlementIds.Contains(current.ChqeueId.Value);
                var mutability = PaymentMethodMutabilityGuard.Evaluate(
                    current,
                    evaluation.Status,
                    installmentPaidAmount,
                    hasClearedChequeSettlements);

                var isUnrecordedPending = evaluation.Status == FinancialCollectionStatus.Outstanding
                                          && current.State == State.PendingPayment
                                          && !current.CashId.HasValue
                                          && !current.TransferId.HasValue
                                          && !current.ChqeueId.HasValue;

                var isEditableInHandOrReturnedCheque =
                    current.Chqeue != null
                    && !current.Chqeue.IsDeleted
                    && !current.CashId.HasValue
                    && !current.TransferId.HasValue
                    && ((evaluation.Status == FinancialCollectionStatus.AwaitingChequeClearance
                         && current.State == State.PendingPayment
                         && current.Chqeue.Status == ChequeStatus.Received
                         && !current.Chqeue.ChequeBankBatchId.HasValue)
                        || (evaluation.Status == FinancialCollectionStatus.Returned
                            && current.State == State.BouncePayment
                            && current.Chqeue.Status == ChequeStatus.Returned));

                var isMutable = (isUnrecordedPending || isEditableInHandOrReturnedCheque)
                                && current.WorkflowGeneration == PaymentWorkflowGeneration.V2
                                && installmentPaidAmount <= 0m
                                && !hasClearedChequeSettlements
                                && mutability.CanSwitchMethod
                                && !mutability.IsHardLocked
                                && persistedEvidence is
                                {
                                    HasSettlementJournal: false,
                                    HasReconciliationExecution: false,
                                    HasReconciliationCase: false
                                };
                if (isMutable)
                {
                    mutableIds.Add(current.Id);
                    continue;
                }

                if (persistedEvidence?.HasReconciliationCase == true
                    || persistedEvidence?.HasReconciliationExecution == true)
                {
                    return ScheduleProtectionValidation.Failure(
                        "This contract contains payments with reconciliation history that cannot be changed by schedule editing.");
                }

                if (installmentPaidAmount > 0m)
                {
                    return ScheduleProtectionValidation.Failure(
                        "This contract contains partially paid installments that cannot be changed by schedule editing.");
                }

                if (hasClearedChequeSettlements)
                {
                    return ScheduleProtectionValidation.Failure(
                        "This contract contains returned cheque history with cleared partial settlements that cannot be changed by schedule editing.");
                }

                return ScheduleProtectionValidation.Failure(evaluation.Status switch
                {
                    FinancialCollectionStatus.Collected =>
                        "This contract contains collected payments that cannot be changed by schedule editing.",
                    FinancialCollectionStatus.AwaitingChequeClearance =>
                        "This contract contains cheques in the banking lifecycle (Sent to Bank). Mark them as Returned or Withdrawn before changing the payment schedule.",
                    FinancialCollectionStatus.Returned =>
                        "This contract contains returned cheque history that cannot be changed by schedule editing.",
                    FinancialCollectionStatus.ReviewRequired =>
                        "This payment requires financial reconciliation and cannot be modified through Contract editing.",
                    _ =>
                        "This payment contains financial evidence and cannot be modified through Contract editing."
                });
            }

            return new ScheduleProtectionValidation(mutableIds);
        }

        private sealed record PaymentVersionValidation(
            IReadOnlyDictionary<int, Guid> Versions,
            string? Error = null)
        {
            public static PaymentVersionValidation Stale() => new(
                new Dictionary<int, Guid>(),
                "The payment schedule was changed by another user. Reload the contract and try again.");
        }

        private sealed record ScheduleProtectionValidation(
            IReadOnlySet<int> MutablePaymentIds,
            string? Error = null)
        {
            public static ScheduleProtectionValidation Failure(string error) =>
                new(new HashSet<int>(), error);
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
            // Compatibility helper retained for callers that only append schedule
            // obligations. Existing financial rows are never edited or removed here;
            // the active Contract Edit path uses the validated method below.
            foreach (var viewPayment in viewPaymentViewModels.Where(payment => payment.Id == 0))
            {
                var payment = viewPayment.PaymentViewModelToModel();
                payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;
                payment.State = State.PendingPayment;
                payment.TypeOfPayment = contractTypeOfPayment;
                _unitOfWork.PaymentRepository.Add(payment);
            }

            _unitOfWork.CommitChanges();
        }

        private ContractOperationResult ApplyValidatedContractPayments(
            ICollection<ViewPaymentViewModel> submittedPayments,
            ICollection<Models.Entities.Payment> currentPayments,
            TypeOfPayment contractTypeOfPayment,
            IReadOnlySet<int> mutablePaymentIds,
            IReadOnlyDictionary<int, Guid> paymentVersions,
            int contractId)
        {
            var userId = CurrentUserId;
            var now = DateTime.Now;
            var submittedById = submittedPayments
                .Where(payment => payment.Id > 0)
                .ToDictionary(payment => payment.Id);
            var existingIds = currentPayments.Select(p => p.Id).ToArray();
            var trackedInstallments = existingIds.Length == 0
                ? new Dictionary<int, ScheduledInstallment>()
                : _unitOfWork.Context.Set<ScheduledInstallment>()
                    .Include(i => i.Transactions)
                    .Where(i => !i.IsDeleted && i.LegacyPaymentId.HasValue && existingIds.Contains(i.LegacyPaymentId.Value))
                    .ToList()
                    .GroupBy(i => i.LegacyPaymentId!.Value)
                    .ToDictionary(g => g.Key, g => g.First());

            var paymentsNeedingChequeReceipt = new List<Models.Entities.Payment>();

            void CancelLinkedCheque(Models.Entities.Payment payment, Cheque cheque, string reason)
            {
                cheque.Status = ChequeStatus.Cancelled;
                cheque.ReturnedDate ??= DateTime.Today;
                if (string.IsNullOrWhiteSpace(cheque.ReturnReason))
                    cheque.ReturnReason = reason;
                cheque.ReturnNotes = string.IsNullOrWhiteSpace(cheque.ReturnNotes)
                    ? reason
                    : $"{cheque.ReturnNotes.Trim()} | {reason}";
                cheque.UpdatedDate = now;
                if (!string.IsNullOrWhiteSpace(userId))
                    cheque.UpdatedByUser = userId;
                _unitOfWork.ChequeRepository.Edit(cheque);

                if (trackedInstallments.TryGetValue(payment.Id, out var inst))
                {
                    foreach (var tx in inst.Transactions.Where(t => !t.IsDeleted && t.ChequeId == cheque.Id && t.Status == PaymentTransactionStatus.Pending))
                    {
                        tx.Status = PaymentTransactionStatus.Cancelled;
                        tx.ReturnedDate ??= DateTime.Today;
                        tx.UpdatedDate = now;
                        if (!string.IsNullOrWhiteSpace(userId))
                            tx.UpdatedByUser = userId;
                    }
                }

                payment.ChqeueId = null;
                payment.Chqeue = null!;
            }

            foreach (var current in currentPayments)
            {
                if (!mutablePaymentIds.Contains(current.Id))
                    continue;

                _unitOfWork.PaymentRepository.SetOriginalVersion(current, paymentVersions[current.Id]);
                if (!submittedById.TryGetValue(current.Id, out var submitted))
                {
                    if (current.Chqeue != null && !current.Chqeue.IsDeleted)
                    {
                        CancelLinkedCheque(current, current.Chqeue, "Installment removed during contract edit (cheque returned to tenant)");
                    }
                    _unitOfWork.PaymentRepository.SoftDelete(current.Id);
                    if (trackedInstallments.TryGetValue(current.Id, out var deletedInstallment)
                        && deletedInstallment.PaidAmount <= 0m)
                    {
                        deletedInstallment.IsDeleted = true;
                    }
                    continue;
                }

                var previousMethod = current.TypeOfPayment;
                var rowMethod = submitted.TypeOfPayment;
                var bankName = rowMethod == TypeOfPayment.Cheque
                    ? submitted.ScheduledChequeBankName?.Trim() ?? string.Empty
                    : string.Empty;
                var chequeNo = rowMethod == TypeOfPayment.Cheque
                    ? submitted.ScheduledChequeNumber?.Trim() ?? string.Empty
                    : string.Empty;
                var transferRef = rowMethod == TypeOfPayment.BankTransfer
                    ? submitted.ScheduledTransferReference?.Trim() ?? string.Empty
                    : string.Empty;

                if (current.Chqeue != null && !current.Chqeue.IsDeleted)
                {
                    if (rowMethod != TypeOfPayment.Cheque)
                    {
                        var oldChequeLabel = string.IsNullOrWhiteSpace(current.Chqeue.ChequeNo)
                            ? $"#{current.Chqeue.Id}"
                            : $"#{current.Chqeue.ChequeNo}";
                        var methodLabel = rowMethod switch
                        {
                            TypeOfPayment.BankTransfer => "Bank Transfer",
                            TypeOfPayment.Cash => "Cash",
                            _ => rowMethod.ToString()
                        };
                        var auditNote = $"Payment method changed from Cheque to {methodLabel} on contract edit. Original Cheque {oldChequeLabel} cancelled and returned to tenant.";
                        CancelLinkedCheque(current, current.Chqeue, auditNote);
                        current.Notes = string.IsNullOrWhiteSpace(current.Notes)
                            ? auditNote
                            : $"{current.Notes.Trim()}\n{auditNote}";
                        current.State = State.PendingPayment;
                    }
                    else if (current.Chqeue.Status == ChequeStatus.Returned)
                    {
                        var oldChequeLabel = string.IsNullOrWhiteSpace(current.Chqeue.ChequeNo)
                            ? $"#{current.Chqeue.Id}"
                            : $"#{current.Chqeue.ChequeNo}";
                        var auditNote = $"Returned Cheque {oldChequeLabel} replaced with updated cheque schedule on contract edit.";
                        CancelLinkedCheque(current, current.Chqeue, auditNote);
                        current.Notes = string.IsNullOrWhiteSpace(current.Notes)
                            ? auditNote
                            : $"{current.Notes.Trim()}\n{auditNote}";
                        current.State = State.PendingPayment;
                        paymentsNeedingChequeReceipt.Add(current);
                    }
                    else
                    {
                        // In-hand Received cheque kept as Cheque: sync cheque details non-destructively
                        current.Chqeue.Amount = submitted.Amount;
                        current.Chqeue.BankName = bankName;
                        current.Chqeue.ChequeNo = chequeNo;
                        current.Chqeue.UpdatedDate = now;
                        if (!string.IsNullOrWhiteSpace(userId))
                            current.Chqeue.UpdatedByUser = userId;
                        _unitOfWork.ChequeRepository.Edit(current.Chqeue);

                        if (trackedInstallments.TryGetValue(current.Id, out var inst))
                        {
                            foreach (var tx in inst.Transactions.Where(t => !t.IsDeleted && t.ChequeId == current.Chqeue.Id && t.Status == PaymentTransactionStatus.Pending))
                            {
                                tx.Amount = submitted.Amount;
                                tx.ChequeBankName = bankName;
                                tx.ChequeNumber = chequeNo;
                                tx.ChequeDueDate = submitted.Date.Date;
                                tx.UpdatedDate = now;
                                if (!string.IsNullOrWhiteSpace(userId))
                                    tx.UpdatedByUser = userId;
                            }
                        }
                    }
                }
                else if (rowMethod == TypeOfPayment.Cheque)
                {
                    paymentsNeedingChequeReceipt.Add(current);
                }

                if (previousMethod != rowMethod && previousMethod != TypeOfPayment.Cheque)
                {
                    var fromLabel = previousMethod == TypeOfPayment.BankTransfer ? "Bank Transfer" : previousMethod.ToString();
                    var toLabel = rowMethod == TypeOfPayment.BankTransfer ? "Bank Transfer" : rowMethod.ToString();
                    var note = $"Payment method changed from {fromLabel} to {toLabel} on contract edit.";
                    current.Notes = string.IsNullOrWhiteSpace(current.Notes)
                        ? note
                        : $"{current.Notes.Trim()}\n{note}";
                }

                current.ScheduledChequeBankName = bankName;
                current.ScheduledChequeNumber = chequeNo;
                current.ScheduledTransferReference = transferRef;
                current.Notes ??= string.Empty;
                current.Amount = submitted.Amount;
                current.Date = submitted.Date.Date;
                current.ObligationPeriodStart = submitted.Date.Date;
                current.ObligationPeriodEnd = submitted.Date.Date;
                current.Type = submitted.Type;
                current.TypeOfPayment = rowMethod;
                _unitOfWork.PaymentRepository.Edit(current);

                if (trackedInstallments.TryGetValue(current.Id, out var linkedInstallment)
                    && linkedInstallment.PaidAmount <= 0m)
                {
                    linkedInstallment.Amount = submitted.Amount;
                    linkedInstallment.DueDate = submitted.Date.Date;
                }
            }

            foreach (var submitted in submittedPayments.Where(payment => payment.Id == 0))
            {
                var rowMethod = submitted.TypeOfPayment;
                var payment = submitted.PaymentViewModelToModel();
                payment.ContractId = contractId;
                payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;
                payment.State = State.PendingPayment;
                payment.TypeOfPayment = rowMethod;
                payment.Notes = submitted.Notes?.Trim() ?? string.Empty;
                payment.ScheduledChequeBankName = rowMethod == TypeOfPayment.Cheque
                    ? submitted.ScheduledChequeBankName?.Trim() ?? string.Empty
                    : string.Empty;
                payment.ScheduledChequeNumber = rowMethod == TypeOfPayment.Cheque
                    ? submitted.ScheduledChequeNumber?.Trim() ?? string.Empty
                    : string.Empty;
                payment.ScheduledTransferReference = rowMethod == TypeOfPayment.BankTransfer
                    ? submitted.ScheduledTransferReference?.Trim() ?? string.Empty
                    : string.Empty;
                payment.ObligationPeriodStart = submitted.Date.Date;
                payment.ObligationPeriodEnd = submitted.Date.Date;
                _unitOfWork.PaymentRepository.Add(payment);
                if (rowMethod == TypeOfPayment.Cheque)
                    paymentsNeedingChequeReceipt.Add(payment);
            }

            _unitOfWork.CommitChanges();

            foreach (var paymentNeedingCheque in paymentsNeedingChequeReceipt)
            {
                var receiptResult = _paymentRecordingService.QueueContractChequeReceipt(
                    _unitOfWork.PaymentRepository.GetPaymnetIncludeAll(paymentNeedingCheque.Id),
                    DateTime.Today);
                if (!receiptResult.Succeeded)
                {
                    return ContractOperationResult.Failure(receiptResult.Errors.Select(error =>
                        new ContractOperationError(error.Field, error.Message)));
                }
            }

            if (paymentsNeedingChequeReceipt.Count > 0)
            {
                _unitOfWork.CommitChanges();
            }

            return ContractOperationResult.Success(contractId);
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
            var body = MailService.HandleOne(_emailService.ReadTemplate(templatePath), contract);
            if (!_emailService.Send(contract.Tenant.Email, title, body))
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
                _emailService.ReadTemplate(templatePath),
                contract,
                evacuation,
                date);
            if (!_emailService.Send(contract.Tenant.Email, title, body))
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
                _emailService.ReadTemplate(templatePath),
                contract,
                announcing);
            if (!_emailService.Send(contract.Tenant.Email, title, body))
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
            currentPayment.UpdatedByUser = CurrentUserId;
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
                contract.UpdatedByUser = CurrentUserId;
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

                }

                _unitOfWork.CommitChanges();
            }
        }

        public ViewCaseContractViewModel GetCase(int id)
        {
            return _unitOfWork.CaseContractRepository.GetByContractId(id).CaseContractModelToViewModel();
        }

        private static void ClearDepositMethods(Models.Entities.Deposit deposit)
        {
            deposit.CashId = null;
            deposit.Cash = null!;
            deposit.ChequeId = null;
            deposit.Cheque = null!;
            deposit.ChequeWithOutDateId = null;
            deposit.ChequeWithOutDate = null!;
        }

        private void CreateScheduledInstallmentsForContract(ViewContractViewModel saved, int projectId)
        {
            var defaultPropertyAccountId = _unitOfWork.Context.Set<PropertyBankAccount>()
                .Where(a => !a.IsDeleted && a.ProjectId == projectId && a.IsActive
                    && a.RoutingRole == RoutingRole.PrimaryBank && a.AccountType == PropertyAccountType.Bank)
                .OrderByDescending(a => a.IsDefault)
                .ThenBy(a => a.Id)
                .Select(a => (int?)a.Id)
                .FirstOrDefault();

            var orderedPayments = _unitOfWork.Context.Set<Models.Entities.Payment>()
                .Where(p => !p.IsDeleted && p.ContractId == saved.Id)
                .OrderBy(p => p.Date)
                .ThenBy(p => p.Id)
                .ToList();

            for (var index = 0; index < orderedPayments.Count; index++)
            {
                var payment = orderedPayments[index];
                var installment = new ScheduledInstallment
                {
                    ContractId = saved.Id,
                    LegacyPaymentId = payment.Id,
                    InstallmentNumber = index + 1,
                    DueDate = payment.Date,
                    Amount = payment.Amount,
                    PaidAmount = 0m,
                    Status = ScheduledInstallmentStatus.Due,
                    Notes = payment.Notes ?? string.Empty
                };

                if (payment.TypeOfPayment == TypeOfPayment.Cheque && payment.ChqeueId.HasValue)
                {
                    var cheque = _unitOfWork.ChequeRepository.Get(payment.ChqeueId.Value);
                    installment.Transactions.Add(new PaymentTransaction
                    {
                        Method = TypeOfPayment.Cheque,
                        Status = PaymentTransactionStatus.Pending,
                        Amount = payment.Amount,
                        TransactionDate = cheque?.ReceivedDate ?? DateTime.Today,
                        PropertyBankAccountId = defaultPropertyAccountId,
                        ChequeId = payment.ChqeueId,
                        ChequeNumber = cheque?.ChequeNo ?? payment.ScheduledChequeNumber ?? string.Empty,
                        ChequeBankName = cheque?.BankName ?? payment.ScheduledChequeBankName ?? string.Empty,
                        ChequeDueDate = payment.Date,
                        Notes = "Initial cheque captured at contract creation."
                    });
                }

                _unitOfWork.Context.Set<ScheduledInstallment>().Add(installment);
            }
        }

        private string SaveOptional(
            IFormFile? file,
            string? existingStorageKey,
            ICollection<string> savedFiles)
        {
            if (file == null)
            {
                return existingStorageKey ?? string.Empty;
            }

            var storageKey = _fileStorageService.Save(file, "contracts");
            savedFiles.Add(storageKey);
            return storageKey;
        }

        private void Cleanup(IEnumerable<string> storageKeys)
        {
            foreach (var storageKey in storageKeys)
            {
                _fileStorageService.Delete(storageKey);
            }
        }
    }
}
