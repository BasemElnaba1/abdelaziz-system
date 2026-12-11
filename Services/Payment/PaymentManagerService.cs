using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Payment;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.Unit;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.Email;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Deposit;
using HossamFullAuth.ViewModels.Expenses;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Data;

namespace HossamFullAuth.Services.Payment
{
    public class PaymentManagerService : IPaymentManagerService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IFileStorageService _fileStorageService;
        private readonly ILogger<PaymentManagerService> _logger;
        private readonly ICurrentUser _currentUser;
        private readonly IEmailService _emailService;
        private readonly IPaymentRecordingService _paymentRecordingService;
        private readonly IPaymentFinancialCollectionEvaluator? _financialCollectionEvaluator;
        private string CurrentUserId => _currentUser.UserId ?? string.Empty;

        public PaymentManagerService(
            IUnitOfWork unitOfWork,
            IFileStorageService fileStorageService,
            ILogger<PaymentManagerService> logger,
            ICurrentUser currentUser,
            IEmailService emailService,
            IPaymentRecordingService paymentRecordingService,
            IPaymentFinancialCollectionEvaluator? financialCollectionEvaluator = null)
        {
            _unitOfWork = unitOfWork;
            _fileStorageService = fileStorageService;
            _logger = logger;
            _currentUser = currentUser;
            _emailService = emailService;
            _paymentRecordingService = paymentRecordingService;
            _financialCollectionEvaluator = financialCollectionEvaluator;
        }

        public IReadOnlyList<CustomizeViewPaymentViewModel> GetPaymentIndex() =>
            GetAllPaymentsIncludeAllDetails()
                .OfType<CustomizeViewPaymentViewModel>()
                .OrderByDescending(payment => payment.Date)
                .ToList();

        public async Task<PaymentIndexViewModel> GetPaymentIndexPageAsync(
            DateTime asOfDate,
            CancellationToken cancellationToken = default)
        {
            var today = asOfDate.Date;
            var payments = GetPaymentIndex();
            var evaluations = await FinancialEvaluator.EvaluateManyAsync(
                payments.Select(payment => payment.PaymnetId).ToArray(),
                cancellationToken);
            foreach (var payment in payments)
                ApplyPresentation(payment, evaluations[payment.PaymnetId], today);
            var properties = payments
                .GroupBy(payment => new { payment.ProjectId, payment.ProjectName })
                .Select(group => new PaymentPropertyFilterViewModel(
                    group.Key.ProjectId,
                    group.Key.ProjectName))
                .OrderBy(project => project.ProjectName)
                .ToList();
            var summary = new PaymentSummaryViewModel(
                payments.Where(payment =>
                        evaluations[payment.PaymnetId].Status == FinancialCollectionStatus.Collected
                        && evaluations[payment.PaymnetId].CollectionDate is { } collectionDate
                        && collectionDate.Year == today.Year
                        && collectionDate.Month == today.Month)
                    .Sum(payment => payment.Amount),
                payments.Where(payment => evaluations[payment.PaymnetId].Status is
                        FinancialCollectionStatus.Outstanding
                        or FinancialCollectionStatus.AwaitingChequeClearance
                        or FinancialCollectionStatus.Returned)
                    .Sum(payment => payment.Amount),
                payments.Count(payment => evaluations[payment.PaymnetId].Status ==
                                          FinancialCollectionStatus.AwaitingChequeClearance),
                payments.Count(payment => evaluations[payment.PaymnetId].Status ==
                                              FinancialCollectionStatus.Outstanding
                                          && payment.Date.Date < today),
                payments.Count(payment => evaluations[payment.PaymnetId].Status ==
                                          FinancialCollectionStatus.Returned),
                payments.Count(payment => evaluations[payment.PaymnetId].Status ==
                                          FinancialCollectionStatus.ReviewRequired));
            return new PaymentIndexViewModel(payments, properties, summary);
        }

        public async Task<IReadOnlyList<CustomizeViewPaymentViewModel>> GetOutstandingPaymentsAsync(
            int? contractId,
            CancellationToken cancellationToken = default)
        {
            var payments = GetAllPaymentsIncludeAllDetails()
                .OfType<CustomizeViewPaymentViewModel>()
                .ToList();
            var evaluations = await FinancialEvaluator.EvaluateManyAsync(
                payments.Select(payment => payment.PaymnetId).ToArray(),
                cancellationToken);
            foreach (var payment in payments)
                ApplyPresentation(payment, evaluations[payment.PaymnetId], DateTime.Today);
            return payments
                .Where(payment => payment.Presentation.CanRecordPayment
                                  && (!contractId.HasValue || payment.ContractId == contractId.Value))
                .OrderBy(payment => payment.Date)
                .ToList();
        }

        public async Task<ViewPaymentViewModel?> GetPayablePaymentAsync(
            int id,
            CancellationToken cancellationToken = default,
            bool allowChequeSwitch = false)
        {
            var payment = GetPaymnetIncludeAll(id);
            if (payment == null) return null;

            var evaluations = await FinancialEvaluator.EvaluateManyAsync([id], cancellationToken);
            if (!evaluations.TryGetValue(id, out var evaluation)) return null;

            ApplyPresentation(payment, evaluation, DateTime.Today);

            var mutability = PaymentMethodMutabilityGuard.Evaluate(payment);
            var isUnrecorded = IsUnrecordedPending(payment);
            var isSwitchableCheque = allowChequeSwitch
                && mutability.CanSwitchMethod
                && mutability.RequiresChequeCancellation;

            if (!isUnrecorded && !isSwitchableCheque) return null;
            if (isUnrecorded && evaluation.Status != FinancialCollectionStatus.Outstanding) return null;
            if (isSwitchableCheque
                && evaluation.Status is not (FinancialCollectionStatus.AwaitingChequeClearance or FinancialCollectionStatus.Returned))
                return null;

            payment.OriginalTypeOfPayment = payment.TypeOfPayment;
            payment.AllowMethodChange = true;
            if (isSwitchableCheque)
            {
                payment.ReplacedChequeNumber = !string.IsNullOrWhiteSpace(payment.Chqeue?.ChequeNo)
                    ? payment.Chqeue.ChequeNo
                    : payment.ScheduledChequeNumber;
                payment.TypeOfPayment = TypeOfPayment.Cash;
            }

            await PopulateRoutingPreviewAsync(payment, cancellationToken);
            return payment;
        }

        public ViewPaymentViewModel? GetActiveContractPayment(int id)
        {
            var payment = Get(id);
            return payment?.Contract?.ContractState == ContractState.New ? payment : null;
        }

        public PaymentOperationResult UpdatePaymentSchedule(
            EditContractViewModel contract,
            ContractPaymentScheduleSubmission schedule,
            string serverPath)
        {
            if (GetContract(contract.Id) == null)
            {
                return PaymentOperationResult.Failure(string.Empty, "This contract no longer exists.");
            }

            if (contract.NoOfPayments <= 0
                || schedule.Ids.Count < contract.NoOfPayments
                || schedule.Dates.Count < contract.NoOfPayments
                || schedule.Amounts.Count < contract.NoOfPayments
                || schedule.States.Count < contract.NoOfPayments)
            {
                return PaymentOperationResult.Failure(nameof(contract.NoOfPayments),
                    "Generate a complete payment schedule before saving.");
            }

            contract.Payments.Clear();
            for (var index = 0; index < contract.NoOfPayments; index++)
            {
                if (!int.TryParse(schedule.Ids[index], out var id)
                    || !DateTime.TryParse(schedule.Dates[index], out var date)
                    || !decimal.TryParse(schedule.Amounts[index], out var amount)
                    || !Enum.TryParse<State>(schedule.States[index], out var state))
                {
                    return PaymentOperationResult.Failure(nameof(contract.Payments),
                        $"Payment schedule row {index + 1} contains an invalid value.");
                }

                contract.Payments.Add(new ViewPaymentViewModel
                {
                    Id = id,
                    Amount = amount,
                    ContractId = contract.Id,
                    Date = date,
                    State = state
                });
            }

            var savedFiles = new List<string>();
            using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                EditCore(contract, true, savedFiles);
                transaction.Commit();
                return PaymentOperationResult.Success(contract.Id);
            }
            catch (FileValidationException exception)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                return PaymentOperationResult.Failure(string.Empty, exception.Message);
            }
            catch (Exception exception)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                _logger.LogError(exception,
                    "Payment schedule update rolled back for contract {ContractId}", contract.Id);
                throw;
            }
        }

        public PaymentOperationResult RecordPayment(ViewPaymentViewModel payment)
            => _paymentRecordingService.Record(payment);

        public PaymentOperationResult RecordSelectedCheques(BulkChequeReceiptViewModel receipt)
            => _paymentRecordingService.RecordSelectedCheques(receipt);

        public bool PreparePaymentForRetry(ViewPaymentViewModel payment)
        {
            var scheduled = GetPaymnetIncludeAll(payment.Id);
            if (scheduled == null) return false;
            var isUnrecorded = IsUnrecordedPending(scheduled);
            var mutability = PaymentMethodMutabilityGuard.Evaluate(scheduled);
            var isSwitchableCheque = payment.AllowMethodChange
                && mutability.CanSwitchMethod
                && mutability.RequiresChequeCancellation;
            if (!isUnrecorded && !isSwitchableCheque)
            {
                return false;
            }

            payment.Contract = scheduled.Contract;
            payment.ContractId = scheduled.ContractId;
            payment.Amount = scheduled.Amount;
            payment.Date = scheduled.Date;
            payment.State = scheduled.State;
            payment.Type = scheduled.Type;
            payment.OriginalTypeOfPayment = scheduled.TypeOfPayment;
            payment.CanSwitchMethod = mutability.CanSwitchMethod;
            payment.IsMethodHardLocked = mutability.IsHardLocked;
            payment.MethodLockReason = mutability.Reason;
            if (isSwitchableCheque)
            {
                payment.ChqeueId = scheduled.ChqeueId;
                payment.Chqeue = scheduled.Chqeue;
                payment.ReplacedChequeNumber = !string.IsNullOrWhiteSpace(scheduled.Chqeue?.ChequeNo)
                    ? scheduled.Chqeue.ChequeNo
                    : scheduled.ScheduledChequeNumber;
            }
            PopulateRoutingPreviewAsync(payment).GetAwaiter().GetResult();
            return true;
        }

        private async Task PopulateRoutingPreviewAsync(
            ViewPaymentViewModel payment,
            CancellationToken cancellationToken = default)
        {
            var projectId = payment.Contract?.Unit?.ProjectId;
            if (!projectId.HasValue || projectId.Value <= 0) return;

            var routing = new Accounts.PaymentRoutingService(_unitOfWork);
            var preview = await routing.GetRoutingPreviewAsync(projectId.Value, cancellationToken);
            if (preview == null) return;

            payment.RoutingPrimaryBankName = preview.PrimaryBankAccountName;
            payment.RoutingCashBoxName = preview.CashBoxAccountName;
            payment.HasCashBox = preview.HasCashBox;
        }

        private static bool IsSwitchableUnpaidCheque(ViewPaymentViewModel? payment) =>
            payment != null
            && PaymentMethodMutabilityGuard.Evaluate(payment) is { CanSwitchMethod: true, RequiresChequeCancellation: true };

        private static bool IsUnrecordedPending(ViewPaymentViewModel? payment) =>
            payment?.State == State.PendingPayment
            && payment.CashId == null
            && payment.TransferId == null
            && payment.ChqeueId == null;

        public PaymentOperationResult BouncePayment(
            int paymentId,
            string reason,
            bool sendEmail,
            string templatePath,
            string attachmentsPath)
        {
            var payment = GetPaymnetIncludeAll(paymentId);
            if (payment?.Contract?.Tenant == null)
            {
                return PaymentOperationResult.Failure(string.Empty, "This payment no longer exists.");
            }
            if (payment.TypeOfPayment == TypeOfPayment.Cheque)
            {
                return PaymentOperationResult.Failure(string.Empty,
                    "Cheque payments can only become bounced when the bank returns the linked cheque.");
            }

            var contractId = ChangeToBouncePayment(paymentId);
            if (sendEmail && !string.IsNullOrWhiteSpace(payment.Contract.Tenant.Email))
            {
                const string title = "Return Cheque";
                var body = MailService.HandleFour(_emailService.ReadTemplate(templatePath), payment, reason);
                if (_emailService.SendWithAttachments(
                        payment.Contract.Tenant.Email,
                        title,
                        attachmentsPath,
                        body))
                {
                    _unitOfWork.EmailContractHistoryRepository.Add(new EmailContractHistory
                    {
                        ContractId = payment.ContractId,
                        TenantId = payment.Contract.TenantId,
                        Title = title,
                        Mail = body
                    });
                    _unitOfWork.CommitChanges();
                }
            }

            return PaymentOperationResult.Success(contractId);
        }

        public void ContractPayments(ICollection<ViewPaymentViewModel> viewPaymentViewModels,
            ICollection<Models.Entities.Payment> paymentModels)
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
                    _unitOfWork.PaymentRepository.SoftDelete(payments[i].Id);
                }

            }

            for (int i = 0; i < viewPayments.Count; i++)
            {
                if (viewPayments[i].Id == 0)
                {
                    var payment = viewPayments[i].PaymentViewModelToModel();
                    payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;
                    _unitOfWork.PaymentRepository.Add(payment);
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
                        payments[j].UpdatedDate = DateTime.Now;
                        _unitOfWork.PaymentRepository.Edit(payments[j]);
                    }
                }
            }
        }

        public bool CreateNew(CreatePaymentViewModel newPayment)
        {
            var payment = newPayment.PaymentViewModelToModel();
            payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;
            _unitOfWork.PaymentRepository.Add(payment);
            _unitOfWork.CommitChanges();
            return true;
        }

        public bool Delete(int id)
        {
            _unitOfWork.PaymentRepository.SoftDelete(id);
            return _unitOfWork.CommitChanges() > 0;
        }

        public void Edit(EditPaymentViewModel payment)
        {
            var currentPayment = _unitOfWork.PaymentRepository.Get(payment.Id);
            currentPayment.Date = payment.Date;
            currentPayment.Amount = currentPayment.Amount;
            currentPayment.UpdatedDate = DateTime.Now;
            currentPayment.State = currentPayment.State;
            currentPayment.Type = currentPayment.Type;
            _unitOfWork.PaymentRepository.Edit(currentPayment);
            _unitOfWork.CommitChanges();
        }

        public ViewPaymentViewModel Get(int id)
        {

            if (_unitOfWork.PaymentRepository.IsExist(id))
            {
                var payment = _unitOfWork.PaymentRepository.Get(id).PaymentModelToViewModel();
                payment.Contract = GetContractDetails(payment.ContractId);
                return payment;
            }

            return null;
        }

        public IEnumerable<ViewUnitViewModel> GetAllOccupiesUnit(int id)
        {
            var units = _unitOfWork.UnitRepository.GetAllOccupiesUnits(id);
            List<ViewUnitViewModel> listOfUnit = new List<ViewUnitViewModel>();
            foreach (var unit in units)
            {
                listOfUnit.Add(unit.UnitModelToViewModel());
            }

            return listOfUnit;
        }

        public List<ViewPaymentViewModel> GetAllPayments()
        {
            var payments = _unitOfWork.PaymentRepository.GetAllNotDeleted();
            List<ViewPaymentViewModel> paymentViewModel = new List<ViewPaymentViewModel>();
            foreach (var item in payments)
            {
                paymentViewModel.Add(item.PaymentModelToViewModel());
            }

            return paymentViewModel;
        }

        public IEnumerable<ViewProjectViewModel> GetAllProjects()
        {
            var projects = _unitOfWork.ProjectRepository.GetAllNotDeleted();
            List<ViewProjectViewModel> pros = new List<ViewProjectViewModel>();
            foreach (var project in projects)
            {
                pros.Add(project.ProjectModelToViewModel());
            }

            return pros;
        }

        public ViewProjectViewModel GetProject(int id)
        {
            if (_unitOfWork.ProjectRepository.IsExist(id))
            {
                return _unitOfWork.ProjectRepository.Get(id).ProjectModelToViewModel();
            }

            return null;
        }



        public IEnumerable<CustomizeViewContractViewModel> Search(int project, int unit, DateTime form, DateTime to)
        {
            IEnumerable<CustomizeViewContractViewModel> paymnets = new List<CustomizeViewContractViewModel>();

            if (project == 0 && unit == 0)
            {
                paymnets = _unitOfWork.PaymentRepository.FindPayment(
                    w => w.Date >= form &&
                         w.Date <= to &&
                         w.IsDeleted == false &&
                         w.Contract.ContractState == ContractState.New);
            }
            else if (project != 0 && unit == 0)
            {
                paymnets = _unitOfWork.PaymentRepository.FindPayment(
                    w => w.IsDeleted == false &&
                         w.Contract.Unit.Project.Id == project &&
                         w.Date >= form &&
                         w.Date <= to &&
                         w.Contract.ContractState == ContractState.New);
            }
            else if (project != 0 && unit != 0)
            {
                paymnets = _unitOfWork.PaymentRepository.FindPayment(
                    w => w.IsDeleted == false &&
                         w.Contract.Unit.Project.Id == project &&
                         w.Contract.Unit.Id == unit &&
                         w.Date >= form &&
                         w.Date <= to &&
                         w.Contract.ContractState == ContractState.New);
            }

            return paymnets;

        }

        public void Terminate(int contractId)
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

        public ViewContractViewModel GetContract(int id)
        {

            return GetContractDetails(id);
        }

        public async Task<ViewContractViewModel?> GetContractPageAsync(
            int id,
            DateTime asOfDate,
            CancellationToken cancellationToken = default)
        {
            var contract = GetContractDetails(id);
            if (contract == null) return null;
            var evaluations = await FinancialEvaluator.EvaluateManyAsync(
                contract.Payments.Select(payment => payment.Id).ToArray(),
                cancellationToken);
            foreach (var payment in contract.Payments)
            {
                if (evaluations.TryGetValue(payment.Id, out var evaluation))
                    ApplyPresentation(payment, evaluation, asOfDate);
            }
            return contract;
        }

        private ViewContractViewModel GetContractDetails(int id)
        {
            if (_unitOfWork.ContractRepository.IsExist(id))
            {
                var result = _unitOfWork.ContractRepository
                    .GetContractIncludeDepositAndTenantAndUnitAndPaymentsAndProjectOfUnitAndTenantIdentification(id);
                switch (result.Deposit.DepositType)
                {
                    case DepositType.Cash:
                        result.Deposit.Cash = _unitOfWork.CashRepository.Get(result.Deposit.CashId);
                        break;
                    case DepositType.Cheque:
                        result.Deposit.Cheque = _unitOfWork.ChequeRepository.Get(result.Deposit.ChequeId);
                        break;
                    case DepositType.ChequeWithOutDate:
                        result.Deposit.ChequeWithOutDate =
                            _unitOfWork.ChequeWithOutDateRepository.Get(result.Deposit.ChequeWithOutDateId);
                        break;
                }

                var temp = result.ContractModelToViewModel();
                temp.Deposit = result.Deposit.DepositModelToViewModel();
                temp.Unit = result.Unit.UnitModelToViewModel();
                temp.Tenant = result.Tenant.TenantModelToViewModel();
                temp.Unit.Project = result.Unit.Project.ProjectModelToViewModel();
                temp.Unit.Project.Owner = result.Unit.Project.Owner?.OwnerModelToViewModel();
                //temp.Payments = result.Payments.Select(r => r.PaymentModelToViewModel()).ToList();
                foreach (var item in result.Payments)
                {
                   var tempPaymnet= item.PaymentModelToViewModel();
                    switch (item.TypeOfPayment)
                    {
                        case TypeOfPayment.BankTransfer:
                            tempPaymnet.Transfer = item.Transfer?.TransferModelToViewModel();
                            break;

                        case TypeOfPayment.Cash:
                            tempPaymnet.Cash = item.Cash?.CashModelToViewModel();
                            break;

                        case TypeOfPayment.Cheque:
                            tempPaymnet.Chqeue = item.Chqeue?.ChequeModelToViewModel();
                            break;
                    }
                    ApplyPresentation(tempPaymnet, item, DateTime.Today);
                    temp.Payments.Add(tempPaymnet);
                }
                return temp;
            }

            return null;
        }

        public void EditPayments(EditContractViewModel contract, string serverPath)
        {
            Edit(contract, true, serverPath);
        }

        //Edit
        public void Edit(EditContractViewModel contract, bool flage, string serverPath)
        {
            var savedFiles = new List<string>();
            try
            {
                EditCore(contract, flage, savedFiles);
            }
            catch (Exception exception)
            {
                Cleanup(savedFiles);
                _logger.LogError(exception,
                    "Payment schedule edit failed for contract {ContractId}", contract.Id);
                throw;
            }
        }

        private void EditCore(
            EditContractViewModel contract,
            bool flage,
            ICollection<string> savedFiles)
        {
            var currentContract =
                _unitOfWork.ContractRepository
                    .GetContractIncludeDepositAndTenantAndUnitAndPaymentsAndProjectOfUnitAndTenantIdentification(
                        contract.Id);
            currentContract.ContractAmount = contract.ContractAmount;
            currentContract.StartDate = contract.StartDate;
            currentContract.CreateContractDate = contract.CreateDate;
            currentContract.EndDate = contract.EndDate;
            currentContract.UnitId = contract.UnitId;
            currentContract.Unit = _unitOfWork.UnitRepository.Get(contract.UnitId);
            currentContract.TenantId = contract.TenantId;
            currentContract.Tenant = _unitOfWork.TenantRepository.Get(contract.TenantId);
            currentContract.TawtheeqNo = contract.TawtheeqNo;
            currentContract.NoOfPayments = contract.NoOfPayments;
            if (flage == false && currentContract.Deposit.Reforms == 0)
            {
                currentContract.TypeOfPayment = contract.TypeOfPayment;
            }
            else
            {
                currentContract.TypeOfPayment = currentContract.TypeOfPayment;
            }

            currentContract.SignAtt = SaveOptional(contract.SignAttachment, contract.SignAtt, savedFiles);
            currentContract.TawtheeqAtt = SaveOptional(contract.TawtheeqAttachment, contract.TawtheeqAtt, savedFiles);
            currentContract.Deposit.DepositType = contract.Deposit.DepositType;
            switch (contract.Deposit.DepositType)
            {
                case DepositType.Cash:
                    currentContract.Deposit.UpdatedDate = DateTime.Now;
                    currentContract.Deposit.Cash.Amount = contract.Deposit.Cash.Amount;
                    currentContract.Deposit.Cash.UpdatedDate = DateTime.Now;
                    currentContract.Deposit.Cash.ReceivedDate = contract.Deposit.Cash.ReceivedDate;
                    currentContract.Deposit.Cash.DateInsideAccount = contract.Deposit.Cash.DateInsideAccount;
                    currentContract.Deposit.Cash.BankStateAtt = SaveOptional(
                        contract.Deposit.Cash.BankStateAtt,
                        contract.Deposit.Cash.BankState,
                        savedFiles);
                    break;
                case DepositType.Cheque:
                    currentContract.Deposit.UpdatedDate = DateTime.Now;
                    currentContract.Deposit.Cheque.UpdatedDate = DateTime.Now;
                    currentContract.Deposit.Cheque.Amount = contract.Deposit.Cheque.Amount;
                    currentContract.Deposit.Cheque.BankName = contract.Deposit.Cheque.BankName;
                    currentContract.Deposit.Cheque.ChequeNo = contract.Deposit.Cheque.ChequeNo;
                    currentContract.Deposit.Cheque.ReceivedDate = contract.Deposit.Cheque.ReceivedDate;
                    currentContract.Deposit.Cheque.CopyAtt = SaveOptional(
                        contract.Deposit.Cheque.CopyAttachment,
                        contract.Deposit.Cheque.CopyAtt,
                        savedFiles);
                    currentContract.Deposit.Cheque.DateOfCollectAtt = SaveOptional(
                        contract.Deposit.Cheque.DateOfCollectAttachment,
                        contract.Deposit.Cheque.DateOfCollectAtt,
                        savedFiles);
                    currentContract.Deposit.Cheque.BankStateAtt = SaveOptional(
                        contract.Deposit.Cheque.BankStateAttachment,
                        contract.Deposit.Cheque.BankStateAtt,
                        savedFiles);
                    break;
                case DepositType.ChequeWithOutDate:
                    currentContract.Deposit.UpdatedDate = DateTime.Now;
                    currentContract.Deposit.ChequeWithOutDate.UpdatedDate = DateTime.Now;
                    currentContract.Deposit.ChequeWithOutDate.Amount = contract.Deposit.ChequeWithOutDate.Amount;
                    break;
            }

            currentContract.UpdatedDate = DateTime.Now;
            ContractPayments(contract.Payments, currentContract.Payments);
            _unitOfWork.ContractRepository.Edit(currentContract);
            _unitOfWork.CommitChanges();
            //Payments 
        }

        public int ChangeToBouncePayment(int paymnetId)
        {
            var payment = _unitOfWork.PaymentRepository.Get(paymnetId);
            if (payment.TypeOfPayment == TypeOfPayment.Cheque)
            {
                throw new InvalidOperationException(
                    "Cheque payments can only become bounced through the cheque return workflow.");
            }
            payment.State = State.BouncePayment;
            payment.UpdatedDate = DateTime.Now;
            payment.ContractId = payment.ContractId;
            payment.Amount = payment.Amount;
            payment.Contract = payment.Contract;
            _unitOfWork.PaymentRepository.Edit(payment);
            _unitOfWork.CommitChanges();
            return payment.ContractId;
        }

        public ViewPaymentViewModel GetBill(int id)
        {
            return null;
            //var bill = _unitOfWork.BillRepository.GetByPaymentId(id);
            //if (bill != null)
            //{
            //    var viewbill = new ViewBillViewModel()
            //    {
            //        Id = bill.Id,
            //        CashId = bill.CashId,
            //        ChqeueId = bill.ChqeueId,
            //        PaymentId = bill.PaymentId,
            //        TransferId = bill.TransferId,
            //        Cash = bill.CashId != null ? bill.Cash.CashModelToViewModel() : null,
            //        Chqeue = bill.ChqeueId != null ? bill.Chqeue.ChequeModelToViewModel() : null,
            //        Transfer = bill.TransferId != null ? bill.Transfer.TransferModelToViewModel() : null
            //    };
            //    var payment = _unitOfWork.PaymentRepository.Get(bill.PaymentId).PaymentModelToViewModel();
            //    payment.Contract = GetContractDetails(payment.ContractId);
            //    viewbill.Payment = payment;
            //    return viewbill;
        }

        public PaymentOperationResult EditPayment(EditPaymentViewModel bill)
        {
            var existing = GetPaymnetIncludeAll(bill.Id);
            if (existing == null)
            {
                return PaymentOperationResult.Failure(string.Empty, "This payment no longer exists.");
            }
            if (existing.TypeOfPayment == TypeOfPayment.Cheque)
            {
                return PaymentOperationResult.Failure(
                    string.Empty,
                    "Cheque details must be managed from the Cheques module.");
            }
            if (existing.State == State.ClearPayment
                && existing.TypeOfPayment is TypeOfPayment.Cash or TypeOfPayment.BankTransfer)
            {
                return PaymentOperationResult.Failure(
                    string.Empty,
                    "Collected payments cannot be financially edited. " +
                    "A dedicated adjustment or reversal workflow is required.");
            }

            var savedFiles = new List<string>();
            using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                EditPaymentCore(bill, savedFiles);
                transaction.Commit();
                return PaymentOperationResult.Success(existing.ContractId);
            }
            catch (FileValidationException exception)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                return PaymentOperationResult.Failure(string.Empty, exception.Message);
            }
            catch (Exception exception)
            {
                transaction.Rollback();
                Cleanup(savedFiles);
                _logger.LogError(exception,
                    "Payment edit rolled back for payment {PaymentId}", bill.Id);
                throw;
            }
        }

        private void EditPaymentCore(EditPaymentViewModel bill, ICollection<string> savedFiles)
        {
            var currentBill = _unitOfWork.PaymentRepository.GetPaymnetIncludeAll(bill.Id);
            if (currentBill != null)
            {
                switch (currentBill.TypeOfPayment)
                {
                    case TypeOfPayment.Cheque:
                        currentBill.Date = bill.Chqeue.ReceivedDate;
                        currentBill.Chqeue.UpdatedDate = DateTime.Now;
                        currentBill.Chqeue.ChequeNo = bill.Chqeue.ChequeNo;
                        currentBill.Chqeue.BankName = bill.Chqeue.BankName;
                        currentBill.Chqeue.Amount = bill.Chqeue.Amount;
                        currentBill.Amount = bill.Chqeue.Amount;
                        currentBill.Chqeue.CopyAtt = SaveOptional(
                            bill.Chqeue.CopyAttachment,
                            currentBill.Chqeue.CopyAtt,
                            savedFiles);
                        currentBill.Chqeue.BankStateAtt = SaveOptional(
                            bill.Chqeue.BankStateAttachment,
                            currentBill.Chqeue.BankStateAtt,
                            savedFiles);
                        currentBill.Chqeue.DateOfCollectAtt = SaveOptional(
                            bill.Chqeue.DateOfCollectAttachment,
                            currentBill.Chqeue.DateOfCollectAtt,
                            savedFiles);
                        currentBill.Chqeue.ReceivedDate = bill.Chqeue.ReceivedDate;
                        break;
                    case TypeOfPayment.BankTransfer:
                        currentBill.Transfer.Amount = bill.Transfer.Amount;
                        currentBill.Amount = bill.Transfer.Amount;
                        currentBill.Transfer.UpdatedDate = DateTime.Now;
                        currentBill.Transfer.TransferApprovalAtt = SaveOptional(
                            bill.Transfer.TransferApprovalAttachment,
                            currentBill.Transfer.TransferApprovalAtt,
                            savedFiles);
                        currentBill.Transfer.BankStateAtt = SaveOptional(
                            bill.Transfer.BankStateAttachment,
                            currentBill.Transfer.BankStateAtt,
                            savedFiles);
                        currentBill.Transfer.DateOfCollect = bill.Transfer.DateOfCollect;
                        break;
                    case TypeOfPayment.Cash:
                        currentBill.Cash.Amount = bill.Cash.Amount;
                        currentBill.Amount = bill.Cash.Amount;
                        currentBill.Date = bill.Cash.ReceivedDate;
                        currentBill.Cash.UpdatedDate = DateTime.Now;
                        currentBill.Cash.DateInsideAccount = bill.Cash.DateInsideAccount;
                        currentBill.Cash.ReceivedDate = bill.Cash.ReceivedDate;
                        currentBill.Cash.BankStateAtt = SaveOptional(
                            bill.Cash.BankStateAtt,
                            currentBill.Cash.BankStateAtt,
                            savedFiles);
                        currentBill.Cash.DepositRecAtt = SaveOptional(
                            bill.Cash.DepositRecAtt,
                            currentBill.Cash.DepositRecAtt,
                            savedFiles);

                        break;
                }

                currentBill.UpdatedDate = DateTime.Now;
                currentBill.UpdatedByUser = CurrentUserId;
                _unitOfWork.PaymentRepository.Edit(currentBill);
                _unitOfWork.CommitChanges();
            }
        }


        public ViewDepositViewModel GetDeposit(int id)
        {
            var deposit = _unitOfWork.DepositRepository.Get(id);
            if (deposit != null)
            {
                switch (deposit.DepositType)
                {
                    case DepositType.Cash:
                        deposit.Cash = _unitOfWork.CashRepository.Get(deposit.CashId);
                        break;
                    case DepositType.Cheque:
                        deposit.Cheque = _unitOfWork.ChequeRepository.Get(deposit.ChequeId);
                        break;
                    case DepositType.ChequeWithOutDate:
                        deposit.ChequeWithOutDate =
                            _unitOfWork.ChequeWithOutDateRepository.Get(deposit.ChequeWithOutDateId);
                        break;
                }

                return deposit.DepositModelToViewModel();
            }

            return null;
        }

        public int EditDeposit(EditDepositViewModel deposit)
        {
            var currentDepsoit = _unitOfWork.DepositRepository.Get(deposit.Id);
            if (currentDepsoit != null && deposit.Reforms > 0)
            {
                currentDepsoit.Reforms = deposit.Reforms;
                currentDepsoit.UpdatedDate = DateTime.Now;
                currentDepsoit.UpdatedByUser = CurrentUserId;
                currentDepsoit.InsideAccount = true;
                _unitOfWork.CommitChanges();
                return _unitOfWork.ContractRepository.GetByDeposit(deposit.Id);
            }

            return 0;
        }

        public List<CustomizeViewPaymentViewModel> GetAllPendingAndBouncePaymnets()
        {
            return _unitOfWork.PaymentRepository.GetAllPendingAndBouncePaymnets()
                .Select(p => p.CustomizeViewPaymentViewModel()).ToList();
        }

        public ViewPaymentViewModel GetPaymnetIncludeAll(int id)
        {
            var result = _unitOfWork.PaymentRepository.GetPaymnetIncludeAll(id);
            if (result == null)
            {
                return null;
            }

            var payment = result.PaymentModelToViewModel();
            payment.Contract = result.Contract.ContractModelToViewModel();
            payment.Contract.Unit = result.Contract.Unit.UnitModelToViewModel();
            payment.Contract.Unit.Project = result.Contract.Unit.Project.ProjectModelToViewModel();
            payment.Contract.Tenant = result.Contract.Tenant.TenantModelToViewModel();
            switch (payment.TypeOfPayment)
            {
                case TypeOfPayment.BankTransfer:
                    if (result.Transfer != null)
                    {
                        payment.Transfer = result.Transfer.TransferModelToViewModel();
                        payment.TransferId = payment.Transfer.Id;
                    }
                    break;
                case TypeOfPayment.Cash:
                    if (result.Cash != null)
                    {
                        payment.Cash = result.Cash.CashModelToViewModel();
                        payment.CashId = payment.Cash.Id;
                    }
                    break;
                case TypeOfPayment.Cheque:
                    if (result.Chqeue != null)
                    {
                        payment.Chqeue = result.Chqeue.ChequeModelToViewModel();
                        payment.ChqeueId = payment.Chqeue.Id;
                    }
                    break;
            }

            ApplyPresentation(payment, result, DateTime.Today);

            return payment;
        }

        public async Task<ViewPaymentViewModel?> GetPaymentDetailsAsync(
            int id,
            DateTime asOfDate,
            CancellationToken cancellationToken = default)
        {
            var payment = GetPaymnetIncludeAll(id);
            if (payment == null) return null;
            var evaluations = await FinancialEvaluator.EvaluateManyAsync([id], cancellationToken);
            if (evaluations.TryGetValue(id, out var evaluation))
                ApplyPresentation(payment, evaluation, asOfDate);
            if (payment.TargetAccountId.HasValue && string.IsNullOrWhiteSpace(payment.TargetAccountName))
            {
                payment.TargetAccountName = _unitOfWork.BankAccountRepository.Get(payment.TargetAccountId.Value)?.AccountName;
            }
            return payment;
        }

        private static void ApplyPresentation(
            CustomizeViewPaymentViewModel payment,
            DateTime asOfDate)
        {
            var hasMethodRecord = payment.Cash != null
                                  || payment.Transfer != null
                                  || payment.Cheque != null;
            payment.Presentation = PaymentPresentationModel.Create(
                payment.State,
                payment.TypeOfPayment,
                payment.Date,
                asOfDate,
                hasMethodRecord,
                payment.Cheque?.Status,
                payment.HasReliableChequeWorkflow,
                payment.Cheque != null);
            payment.StatusBadge = payment.Presentation.StatusBadge;
        }

        private static void ApplyPresentation(
            CustomizeViewPaymentViewModel payment,
            FinancialCollectionEvaluation evaluation,
            DateTime asOfDate)
        {
            var hasMethodRecord = payment.Cash != null
                                  || payment.Transfer != null
                                  || payment.Cheque != null;
            payment.FinancialCollectionStatus = evaluation.Status;
            payment.FinancialCollectionDate = evaluation.CollectionDate;
            payment.Presentation = PaymentPresentationModel.Create(
                payment.State,
                payment.TypeOfPayment,
                payment.Date,
                asOfDate,
                hasMethodRecord,
                payment.Cheque?.Status,
                payment.HasReliableChequeWorkflow,
                payment.Cheque != null,
                evaluation.Status);
            payment.StatusBadge = payment.Presentation.StatusBadge;
        }

        private static void ApplyPresentation(
            ViewPaymentViewModel payment,
            FinancialCollectionEvaluation evaluation,
            DateTime asOfDate)
        {
            var hasMethodRecord = payment.CashId.HasValue
                                  || payment.TransferId.HasValue
                                  || payment.ChqeueId.HasValue;
            payment.FinancialCollectionStatus = evaluation.Status;
            payment.FinancialCollectionDate = evaluation.CollectionDate;
            payment.Presentation = PaymentPresentationModel.Create(
                payment.State,
                payment.TypeOfPayment,
                payment.Date,
                asOfDate,
                hasMethodRecord,
                payment.Chqeue?.Status,
                payment.TypeOfPayment == TypeOfPayment.Cheque
                && payment.Chqeue != null,
                payment.ChqeueId.HasValue,
                evaluation.Status);
            payment.StatusBadge = payment.Presentation.StatusBadge;
            var mutability = PaymentMethodMutabilityGuard.Evaluate(payment);
            payment.CanSwitchMethod = mutability.CanSwitchMethod;
            payment.IsMethodHardLocked = mutability.IsHardLocked;
            payment.MethodLockReason = mutability.Reason;
        }

        private IPaymentFinancialCollectionEvaluator FinancialEvaluator =>
            _financialCollectionEvaluator
            ?? throw new InvalidOperationException(
                "Financial collection evaluation is required for operational Payment decisions.");

        private static void ApplyPresentation(
            ViewPaymentViewModel payment,
            Models.Entities.Payment entity,
            DateTime asOfDate)
        {
            var hasMethodRecord = entity.CashId.HasValue
                                  || entity.TransferId.HasValue
                                  || entity.ChqeueId.HasValue;
            var hasReliableChequeWorkflow = entity.TypeOfPayment == TypeOfPayment.Cheque
                                            && entity.Chqeue != null
                                            && entity.WorkflowGeneration == PaymentWorkflowGeneration.V2;
            payment.Presentation = PaymentPresentationModel.Create(
                entity.State,
                entity.TypeOfPayment,
                entity.Date,
                asOfDate,
                hasMethodRecord,
                entity.Chqeue?.Status,
                hasReliableChequeWorkflow,
                entity.ChqeueId.HasValue);
            payment.StatusBadge = payment.Presentation.StatusBadge;
            var mutability = PaymentMethodMutabilityGuard.Evaluate(payment);
            payment.CanSwitchMethod = mutability.CanSwitchMethod;
            payment.IsMethodHardLocked = mutability.IsHardLocked;
            payment.MethodLockReason = mutability.Reason;
        }

        public IEnumerable<CustomizeViewContractViewModel> GetAllPaymentsIncludeAllDetails()
        {
            return _unitOfWork.PaymentRepository.GetAllPaymentsIncludeAllDetails()
                .Select(l => l.CustomizeViewPaymentViewModel());
        }
        public IEnumerable<CustomizeViewPaymentViewModel> GetAllPendingToToday()
        {
            return _unitOfWork.PaymentRepository.GetAllPendingToToday()
                .Select(l => l.CustomizeViewPaymentViewModel());
        }

        public void AddAttachment(int id, HttpPostedFileBase attachment, string mapPath)
        {
            var payment = _unitOfWork.PaymentRepository.GetPaymnetIncludeAll(id);
            payment.UpdatedDate = DateTime.Now;
            payment.UpdatedByUser = CurrentUserId;
            switch (payment.Contract.TypeOfPayment)
            {
                case TypeOfPayment.BankTransfer:
                    payment.Transfer.UpdatedByUser = CurrentUserId;
                    payment.Transfer.UpdatedDate = DateTime.Now;
                    payment.Transfer.TransferApprovalAtt =
                        AttachmentService.CheckFileAbleToSave(attachment)
                            ? AttachmentService.SaveImg(attachment, mapPath,
                                "Contract")
                            : payment.Transfer.TransferApprovalAtt;
                    break;
                case TypeOfPayment.Cash:
                    payment.Cash.UpdatedByUser = CurrentUserId;
                    payment.Cash.UpdatedDate = DateTime.Now;
                    payment.Cash.BankStateAtt =
                        AttachmentService.CheckFileAbleToSave(attachment)
                            ? AttachmentService.SaveImg(attachment, mapPath,
                                "Contract")
                            : payment.Cash.BankStateAtt;
                    break;
                case TypeOfPayment.Cheque:
                    payment.Chqeue.UpdatedByUser = CurrentUserId;
                    payment.Chqeue.UpdatedDate = DateTime.Now;
                    payment.Chqeue.CopyAtt =
                        AttachmentService.CheckFileAbleToSave(attachment)
                            ? AttachmentService.SaveImg(attachment, mapPath,
                                "Contract")
                            : payment.Chqeue.CopyAtt;
                    break;
            }

            _unitOfWork.CommitChanges();
        }

        public List<CustomizeViewPaymentViewModel> GetAllPaymentsInDate(int month, int nowMonth, int ProjectId)
        {
            return _unitOfWork.PaymentRepository.GetAllPaymentsInDate(month, nowMonth, ProjectId)
                .Select(l => l.CustomizeViewPaymentViewModel()).ToList();
        }

        public IEnumerable<CustomizeViewPaymentViewModel> GetInRange(int id, DateTime from, DateTime to)
        {
            return _unitOfWork.PaymentRepository.GetInRange(id, from, to)
                .Select(l =>
                    l.CustomizeViewPaymentViewModel()); //.Distinct(new CustomizeViewPaymentViewModelCompare());

        }

        public IEnumerable<CustomizeViewPaymentViewModel> GetAllPaymentsInFullDate(DateTime startDate, DateTime endDate,
            int projectId)
        {
            return _unitOfWork.PaymentRepository.GetAllPaymentsInFullDate(startDate, endDate, projectId)
                .Select(l => l.CustomizeViewPaymentViewModel()).ToList();
        }

        public IEnumerable<Models.Entities.Expenses> GetAllExpenses(DateTime startDate, DateTime endDate, int unitId)
        {
            return _unitOfWork.ExpensesRepository.GetExpensesForUnit(new CreateProjectExpensesReportViewModel()
            {
                UnitId = unitId,
                FromDate = startDate,
                ToDate = endDate
            });
        }

        public IEnumerable<ViewContractViewModel> GetLastTwoContract(int itemUnitId)
        {
            return _unitOfWork.ContractRepository.GetLastTwoContract(itemUnitId)
                .Select(l => l.ContractModelToViewModel()).ToList();
        }

        public void AddAttac(ViewPaymentViewModel bill, string serverPath)
        {
            var savedFiles = new List<string>();
            try
            {
                AddAttachmentsCore(bill, savedFiles);
            }
            catch (Exception exception)
            {
                Cleanup(savedFiles);
                _logger.LogError(exception,
                    "Payment attachment update failed for payment {PaymentId}", bill.Id);
                throw;
            }
        }

        private void AddAttachmentsCore(
            ViewPaymentViewModel bill,
            ICollection<string> savedFiles)
        {
            var currentBill = _unitOfWork.PaymentRepository.GetPaymnetIncludeAll(bill.Id);
            if (currentBill != null)
            {

                switch (currentBill.TypeOfPayment)
                {
                    case TypeOfPayment.Cheque:
                        currentBill.Chqeue.UpdatedDate = DateTime.Now;
                        currentBill.Chqeue.CopyAtt = SaveOptional(bill.Chqeue.CopyAttachment, currentBill.Chqeue.CopyAtt, savedFiles);
                        currentBill.Chqeue.BankStateAtt = SaveOptional(bill.Chqeue.BankStateAttachment, currentBill.Chqeue.BankStateAtt, savedFiles);
                        currentBill.Chqeue.DateOfCollectAtt = SaveOptional(bill.Chqeue.DateOfCollectAttachment, currentBill.Chqeue.DateOfCollectAtt, savedFiles);
                        break;
                    case TypeOfPayment.BankTransfer:
                        currentBill.Transfer.UpdatedDate = DateTime.Now;
                        currentBill.Transfer.TransferApprovalAtt = SaveOptional(bill.Transfer.TransferApprovalAttachment, currentBill.Transfer.TransferApprovalAtt, savedFiles);
                        currentBill.Transfer.BankStateAtt = SaveOptional(bill.Transfer.BankStateAttachment, currentBill.Transfer.BankStateAtt, savedFiles);
                        break;
                    case TypeOfPayment.Cash:
                        currentBill.Cash.UpdatedDate = DateTime.Now;
                        currentBill.Cash.BankStateAtt = SaveOptional(bill.Cash.BankStateAtt, currentBill.Cash.BankStateAtt, savedFiles);
                        currentBill.Cash.DepositRecAtt = SaveOptional(bill.Cash.DepositRecAtt, currentBill.Cash.DepositRecAtt, savedFiles);

                        break;
                }

                currentBill.UpdatedDate = DateTime.Now;
                currentBill.UpdatedByUser = CurrentUserId;
                _unitOfWork.PaymentRepository.Edit(currentBill);
                _unitOfWork.CommitChanges();
            }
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

        public void EditPaymentNotes(EditPaymentNotesViewModel model)
        {
            var currentPayment = _unitOfWork.PaymentRepository.Get(model.PaymentId);
            if (currentPayment != null)
            {

                currentPayment.Notes = model.Notes;
                _unitOfWork.PaymentRepository.Edit(currentPayment);
                _unitOfWork.CommitChanges();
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

            var storageKey = _fileStorageService.Save(file, "payments");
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
