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
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Deposit;
using HossamFullAuth.ViewModels.Expenses;

namespace HossamFullAuth.Services.Payment
{
    public class PaymentManagerService : IPaymentManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public PaymentManagerService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public IReadOnlyList<CustomizeViewPaymentViewModel> GetPaymentIndex() =>
            GetAllPaymentsIncludeAllDetails()
                .OfType<CustomizeViewPaymentViewModel>()
                .OrderByDescending(payment => payment.Date)
                .ToList();

        public PaymentIndexViewModel GetPaymentIndexPage(DateTime asOfDate)
        {
            var today = asOfDate.Date;
            var payments = GetPaymentIndex();
            foreach (var payment in payments)
                payment.StatusBadge = PaymentStatusBadgeModel.Create(payment.State, payment.Date, today);
            var properties = payments
                .GroupBy(payment => new { payment.ProjectId, payment.ProjectName })
                .Select(group => new PaymentPropertyFilterViewModel(
                    group.Key.ProjectId,
                    group.Key.ProjectName))
                .OrderBy(project => project.ProjectName)
                .ToList();
            var summary = new PaymentSummaryViewModel(
                payments.Where(payment => payment.State == State.ClearPayment
                                          && payment.Date.Year == today.Year
                                          && payment.Date.Month == today.Month)
                    .Sum(payment => payment.Amount),
                payments.Where(payment => payment.State != State.ClearPayment)
                    .Sum(payment => payment.Amount),
                payments.Count(payment => payment.State == State.ClearPayment),
                payments.Count(payment => payment.State == State.PendingPayment
                                          && payment.Date.Date < today),
                payments.Count(payment => payment.State == State.BouncePayment));
            return new PaymentIndexViewModel(payments, properties, summary);
        }

        public IReadOnlyList<CustomizeViewPaymentViewModel> GetOutstandingPayments(int? contractId) =>
            GetAllPaymentsIncludeAllDetails()
                .OfType<CustomizeViewPaymentViewModel>()
                .Where(payment => payment.State != State.ClearPayment
                                  && (!contractId.HasValue || payment.ContractId == contractId.Value))
                .OrderBy(payment => payment.Date)
                .ToList();

        public ViewPaymentViewModel? GetPayablePayment(int id)
        {
            var payment = GetPaymnetIncludeAll(id);
            return payment?.State != State.ClearPayment ? payment : null;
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

            EditPayments(contract, serverPath);
            return PaymentOperationResult.Success(contract.Id);
        }

        public PaymentOperationResult RecordPayment(ViewPaymentViewModel payment, string serverPath)
        {
            var scheduled = GetPayablePayment(payment.Id);
            if (scheduled == null)
            {
                return PaymentOperationResult.Failure(string.Empty,
                    "This scheduled payment no longer exists or has already been cleared.");
            }

            var receivedAmount = payment.TypeOfPayment switch
            {
                TypeOfPayment.Cheque => payment.Chqeue?.Amount,
                TypeOfPayment.BankTransfer => payment.Transfer?.Amount,
                TypeOfPayment.Cash => payment.Cash?.Amount,
                _ => null
            };
            if (!receivedAmount.HasValue)
            {
                return PaymentOperationResult.Failure(nameof(payment.TypeOfPayment),
                    "Enter the details for the selected payment method.");
            }

            if (receivedAmount.Value < scheduled.Amount)
            {
                return PaymentOperationResult.Failure(nameof(payment.Amount),
                    "The received amount cannot be less than the scheduled payment amount.");
            }

            payment.Notes ??= string.Empty;
            Pay(payment, serverPath);
            return PaymentOperationResult.Success(scheduled.ContractId);
        }

        public bool PreparePaymentForRetry(ViewPaymentViewModel payment)
        {
            var scheduled = GetPaymnetIncludeAll(payment.Id);
            if (scheduled == null)
            {
                return false;
            }

            payment.Contract = scheduled.Contract;
            payment.ContractId = scheduled.ContractId;
            payment.Amount = scheduled.Amount;
            payment.Date = scheduled.Date;
            payment.State = scheduled.State;
            payment.Type = scheduled.Type;
            return true;
        }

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

            var contractId = ChangeToBouncePayment(paymentId);
            if (sendEmail && !string.IsNullOrWhiteSpace(payment.Contract.Tenant.Email))
            {
                const string title = "Return Cheque";
                var body = MailService.HandleFour(FileService.ReadFile(templatePath), payment, reason);
                if (MailService.SendMailWithAttachments(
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
                    _unitOfWork.PaymentRepository.Remove(payments[i].Id);
                    _unitOfWork.CommitChanges();
                }

            }

            for (int i = 0; i < viewPayments.Count; i++)
            {
                if (viewPayments[i].Id == 0)
                {
                    _unitOfWork.PaymentRepository.Add(viewPayments[i].PaymentViewModelToModel());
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
                        payments[j].UpdatedDate = DateTime.Now;
                        _unitOfWork.PaymentRepository.Edit(payments[j]);
                        _unitOfWork.CommitChanges();
                    }
                }
            }

        }

        public bool CreateNew(CreatePaymentViewModel newPayment)
        {
            _unitOfWork.PaymentRepository.Add(newPayment.PaymentViewModelToModel());
            _unitOfWork.CommitChanges();
            return true;
        }

        public bool Delete(int id)
        {
            _unitOfWork.PaymentRepository.Remove(id);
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

        public void Pay(ViewPaymentViewModel bill, string serverPath)
        {
            var currentBill = _unitOfWork.PaymentRepository.GetPaymnetIncludeAll(bill.Id);
            var currentUserId = ApplicationUserService.GetUser()?.Id;
            if (currentBill != null)
            {
                if (bill.TypeOfPayment != currentBill.TypeOfPayment)
                {
                    currentBill.TypeOfPayment = bill.TypeOfPayment;
                    currentBill.Notes = bill.Notes;
                    switch (bill.TypeOfPayment)
                    {
                        case TypeOfPayment.Cheque:
                            var cheque = new Cheque()
                            {
                                DateOfCollect = bill.Chqeue.DateOfCollect,
                                DateInsideAccount = bill.Chqeue.DateInsideAccount,
                                ChequeNo = bill.Chqeue.ChequeNo,
                                BankName = bill.Chqeue.BankName,
                                CopyAtt =
                                    AttachmentService.CheckFileAbleToSave(bill.Chqeue.CopyAttachment)
                                        ? AttachmentService.SaveImg(bill.Chqeue.CopyAttachment, serverPath, "Contract")
                                        : string.Empty,
                                BankStateAtt =
                                    AttachmentService.CheckFileAbleToSave(bill.Chqeue.BankStateAttachment)
                                        ? AttachmentService.SaveImg(bill.Chqeue.BankStateAttachment, serverPath,
                                            "Contract")
                                        : string.Empty,
                                DateOfCollectAtt =
                                    AttachmentService.CheckFileAbleToSave(bill.Chqeue.DateOfCollectAttachment)
                                        ? AttachmentService.SaveImg(bill.Chqeue.DateOfCollectAttachment, serverPath,
                                            "Contract")
                                        : string.Empty,
                                Id = 0,
                                ReceivedDate = bill.Chqeue.ReceivedDate,
                                Amount = bill.Chqeue.Amount,
                                CreatedByUser = currentUserId,
                                UpdatedByUser = currentUserId
                            };
                            _unitOfWork.ChequeRepository.Add(cheque);
                            _unitOfWork.CommitChanges();
                            currentBill.Chqeue = cheque;

                            currentBill.ChqeueId = cheque.Id;
                            break;
                        case TypeOfPayment.BankTransfer:
                            var transfer =
                                new Transfer()
                                {
                                    Id = 0,
                                    TransferApprovalAtt =
                                        AttachmentService.CheckFileAbleToSave(bill.Transfer.TransferApprovalAttachment)
                                            ? AttachmentService.SaveImg(bill.Transfer.TransferApprovalAttachment,
                                                serverPath,
                                                "Contract")
                                            : string.Empty,
                                    BankStateAtt =
                                        AttachmentService.CheckFileAbleToSave(bill.Transfer.BankStateAttachment)
                                            ? AttachmentService.SaveImg(bill.Transfer.BankStateAttachment, serverPath,
                                                "Contract")
                                            : string.Empty,
                                    DateOfCollect = bill.Transfer.DateOfCollect,
                                    Amount = bill.Transfer.Amount,
                                    CreatedByUser = currentUserId,
                                    UpdatedByUser = currentUserId
                                };
                            _unitOfWork.BankTransferRepository.Add(transfer);
                            _unitOfWork.CommitChanges();
                            currentBill.Transfer = transfer;
                            currentBill.TransferId = transfer.Id;
                            break;
                        case TypeOfPayment.Cash:
                            var cash = bill.Cash.CashViewModelToModel();

                            cash.Id = 0;
                            cash.BankStateAtt =
                                AttachmentService.CheckFileAbleToSave(bill.Cash.BankStateAtt)
                                    ? AttachmentService.SaveImg(bill.Cash.BankStateAtt, serverPath, "Contract")
                                    : string.Empty;
                            cash.DepositRecAtt =
                                AttachmentService.CheckFileAbleToSave(bill.Cash.DepositRecAtt)
                                    ? AttachmentService.SaveImg(bill.Cash.DepositRecAtt, serverPath, "Contract")
                                    : string.Empty;
                            cash.CreatedByUser = currentUserId;
                            cash.UpdatedByUser = currentUserId;

                            _unitOfWork.CashRepository.Add(cash);
                            _unitOfWork.CommitChanges();


                            currentBill.CashId = cash.Id;
                            currentBill.Cash = cash;
                            break;
                    }
                }
                else
                {
                    currentBill.Notes = bill.Notes;
                    switch (bill.TypeOfPayment)
                    {
                        case TypeOfPayment.Cheque:
                            currentBill.Date = bill.Chqeue.ReceivedDate;
                            currentBill.Chqeue.UpdatedDate = DateTime.Now;
                            currentBill.Chqeue.UpdatedByUser = ApplicationUserService.GetUser().Id;
                            currentBill.Chqeue.DateOfCollect = bill.Chqeue.DateOfCollect;
                            currentBill.Chqeue.DateInsideAccount = bill.Chqeue.DateInsideAccount;
                            currentBill.Chqeue.ChequeNo = bill.Chqeue.ChequeNo;
                            currentBill.Chqeue.BankName = bill.Chqeue.BankName;
                            currentBill.Chqeue.CopyAtt =
                                AttachmentService.CheckFileAbleToSave(bill.Chqeue.CopyAttachment)
                                    ? AttachmentService.SaveImg(bill.Chqeue.CopyAttachment, serverPath, "Contract")
                                    : currentBill.Chqeue.CopyAtt;
                            currentBill.Chqeue.BankStateAtt =
                                AttachmentService.CheckFileAbleToSave(bill.Chqeue.BankStateAttachment)
                                    ? AttachmentService.SaveImg(bill.Chqeue.BankStateAttachment, serverPath, "Contract")
                                    : currentBill.Chqeue.BankStateAtt;
                            currentBill.Chqeue.DateOfCollectAtt =
                                AttachmentService.CheckFileAbleToSave(bill.Chqeue.DateOfCollectAttachment)
                                    ? AttachmentService.SaveImg(bill.Chqeue.DateOfCollectAttachment, serverPath,
                                        "Contract")
                                    : currentBill.Chqeue.DateOfCollectAtt;
                            break;
                        case TypeOfPayment.BankTransfer:

                            currentBill.Transfer.UpdatedDate = DateTime.Now;
                            currentBill.Transfer.UpdatedByUser = ApplicationUserService.GetUser().Id;
                            currentBill.Transfer.TransferApprovalAtt =
                                AttachmentService.CheckFileAbleToSave(bill.Transfer.TransferApprovalAttachment)
                                    ? AttachmentService.SaveImg(bill.Transfer.TransferApprovalAttachment, serverPath,
                                        "Contract")
                                    : currentBill.Transfer.TransferApprovalAtt;
                            currentBill.Transfer.BankStateAtt =
                                AttachmentService.CheckFileAbleToSave(bill.Transfer.BankStateAttachment)
                                    ? AttachmentService.SaveImg(bill.Transfer.BankStateAttachment, serverPath,
                                        "Contract")
                                    : currentBill.Transfer.BankStateAtt;
                            currentBill.Transfer.DateOfCollect = bill.Transfer.DateOfCollect;
                            break;
                        case TypeOfPayment.Cash:
                            currentBill.Date = bill.Cash.ReceivedDate;
                            currentBill.Cash.UpdatedDate = DateTime.Now;
                            currentBill.Cash.UpdatedByUser = ApplicationUserService.GetUser().Id;
                            currentBill.Cash.DateInsideAccount = bill.Cash.DateInsideAccount;
                            currentBill.Cash.BankStateAtt =
                                AttachmentService.CheckFileAbleToSave(bill.Cash.BankStateAtt)
                                    ? AttachmentService.SaveImg(bill.Cash.BankStateAtt, serverPath, "Contract")
                                    : currentBill.Cash.BankStateAtt;
                            currentBill.Cash.DepositRecAtt =
                                AttachmentService.CheckFileAbleToSave(bill.Cash.DepositRecAtt)
                                    ? AttachmentService.SaveImg(bill.Cash.DepositRecAtt, serverPath, "Contract")
                                    : currentBill.Cash.DepositRecAtt;
                            break;
                    }

                }

                currentBill.State = State.ClearPayment;
                currentBill.UpdatedByUser = ApplicationUserService.GetUser().Id;
                currentBill.UpdatedDate = DateTime.Now;
                _unitOfWork.PaymentRepository.Edit(currentBill);
                _unitOfWork.CommitChanges();
                if (currentBill.Type == PaymentType.RentPayment)
                {
                    var bankAccountId = currentBill.Contract.Unit.Project.BankAccountsId;
                    if (bankAccountId.HasValue)
                    {
                        var bankAccount = _unitOfWork.BankAccountRepository.Get(bankAccountId.Value);
                        bankAccount.AccountValue = bankAccount.AccountValue + currentBill.Amount;
                        _unitOfWork.BankAccountRepository.Edit(bankAccount);
                        _unitOfWork.CommitChanges();
                    }
                }

            }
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
                    _unitOfWork.PaymentRepository.Remove(payment.Id);
                }
            }

            _unitOfWork.CommitChanges();
        }

        public ViewContractViewModel GetContract(int id)
        {

            return GetContractDetails(id);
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
                    tempPaymnet.StatusBadge = PaymentStatusBadgeModel.Create(
                        tempPaymnet.State,
                        tempPaymnet.Date,
                        DateTime.Today);
                    switch (item.TypeOfPayment)
                    {
                        case TypeOfPayment.BankTransfer:
                            tempPaymnet.Transfer = item.Transfer.TransferModelToViewModel();
                            temp.Payments.Add(tempPaymnet);
                            break;

                        case TypeOfPayment.Cash:
                            tempPaymnet.Cash = item.Cash.CashModelToViewModel();
                            temp.Payments.Add(tempPaymnet);
                            break;

                        case TypeOfPayment.Cheque:
                            tempPaymnet.Chqeue = item.Chqeue.ChequeModelToViewModel();
                            temp.Payments.Add(tempPaymnet);
                            break;
                    }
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

            currentContract.SignAtt = AttachmentService.CheckFileAbleToSave(contract.SignAttachment)
                ? AttachmentService.SaveImg(contract.SignAttachment, serverPath, "Contract")
                : contract.SignAtt;
            currentContract.TawtheeqAtt = AttachmentService.CheckFileAbleToSave(contract.TawtheeqAttachment)
                ? AttachmentService.SaveImg(contract.TawtheeqAttachment, serverPath, "Contract")
                : contract.TawtheeqAtt;
            currentContract.Deposit.DepositType = contract.Deposit.DepositType;
            switch (contract.Deposit.DepositType)
            {
                case DepositType.Cash:
                    currentContract.Deposit.UpdatedDate = DateTime.Now;
                    currentContract.Deposit.Cash.Amount = contract.Deposit.Cash.Amount;
                    currentContract.Deposit.Cash.UpdatedDate = DateTime.Now;
                    currentContract.Deposit.Cash.ReceivedDate = contract.Deposit.Cash.ReceivedDate;
                    currentContract.Deposit.Cash.DateInsideAccount = contract.Deposit.Cash.DateInsideAccount;
                    currentContract.Deposit.Cash.BankStateAtt =
                        AttachmentService.CheckFileAbleToSave(contract.Deposit.Cash.BankStateAtt)
                            ? AttachmentService.SaveImg(contract.Deposit.Cash.BankStateAtt, serverPath, "Contract")
                            : contract.Deposit.Cash.BankState;
                    break;
                case DepositType.Cheque:
                    currentContract.Deposit.UpdatedDate = DateTime.Now;
                    currentContract.Deposit.Cheque.UpdatedDate = DateTime.Now;
                    currentContract.Deposit.Cheque.Amount = contract.Deposit.Cheque.Amount;
                    currentContract.Deposit.Cheque.BankName = contract.Deposit.Cheque.BankName;
                    currentContract.Deposit.Cheque.ChequeNo = contract.Deposit.Cheque.ChequeNo;
                    currentContract.Deposit.Cheque.ReceivedDate = contract.Deposit.Cheque.ReceivedDate;
                    currentContract.Deposit.Cheque.DateInsideAccount = contract.Deposit.Cheque.DateInsideAccount;
                    currentContract.Deposit.Cheque.DateOfCollect = contract.Deposit.Cheque.DateOfCollect;
                    currentContract.Deposit.Cheque.CopyAtt =
                        AttachmentService.CheckFileAbleToSave(contract.Deposit.Cheque.CopyAttachment)
                            ? AttachmentService.SaveImg(contract.Deposit.Cheque.CopyAttachment, serverPath, "Contract")
                            : contract.Deposit.Cheque.CopyAtt;
                    currentContract.Deposit.Cheque.DateOfCollectAtt =
                        AttachmentService.CheckFileAbleToSave(contract.Deposit.Cheque.DateOfCollectAttachment)
                            ? AttachmentService.SaveImg(contract.Deposit.Cheque.DateOfCollectAttachment, serverPath,
                                "Contract")
                            : contract.Deposit.Cheque.DateOfCollectAtt;
                    currentContract.Deposit.Cheque.BankStateAtt =
                        AttachmentService.CheckFileAbleToSave(contract.Deposit.Cheque.BankStateAttachment)
                            ? AttachmentService.SaveImg(contract.Deposit.Cheque.BankStateAttachment, serverPath,
                                "Contract")
                            : contract.Deposit.Cheque.BankStateAtt;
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

        public void EditPayment(EditPaymentViewModel bill, string serverPath)
        {
            var currentBill = _unitOfWork.PaymentRepository.GetPaymnetIncludeAll(bill.Id);
            if (currentBill != null)
            {
                switch (currentBill.TypeOfPayment)
                {
                    case TypeOfPayment.Cheque:
                        currentBill.Date = bill.Chqeue.ReceivedDate;
                        currentBill.Chqeue.UpdatedDate = DateTime.Now;
                        currentBill.Chqeue.DateOfCollect = bill.Chqeue.DateOfCollect;
                        currentBill.Chqeue.DateInsideAccount = bill.Chqeue.DateInsideAccount;
                        currentBill.Chqeue.ChequeNo = bill.Chqeue.ChequeNo;
                        currentBill.Chqeue.BankName = bill.Chqeue.BankName;
                        currentBill.Chqeue.Amount = bill.Chqeue.Amount;
                        currentBill.Amount = bill.Chqeue.Amount;
                        currentBill.Chqeue.CopyAtt = AttachmentService.CheckFileAbleToSave(bill.Chqeue.CopyAttachment)
                            ? AttachmentService.SaveImg(bill.Chqeue.CopyAttachment, serverPath, "Contract")
                            : currentBill.Chqeue.CopyAtt;
                        currentBill.Chqeue.BankStateAtt =
                            AttachmentService.CheckFileAbleToSave(bill.Chqeue.BankStateAttachment)
                                ? AttachmentService.SaveImg(bill.Chqeue.BankStateAttachment, serverPath, "Contract")
                                : currentBill.Chqeue.BankStateAtt;
                        currentBill.Chqeue.DateOfCollectAtt =
                            AttachmentService.CheckFileAbleToSave(bill.Chqeue.DateOfCollectAttachment)
                                ? AttachmentService.SaveImg(bill.Chqeue.DateOfCollectAttachment, serverPath, "Contract")
                                : currentBill.Chqeue.DateOfCollectAtt;
                        currentBill.Chqeue.ReceivedDate = bill.Chqeue.ReceivedDate;
                        break;
                    case TypeOfPayment.BankTransfer:
                        currentBill.Transfer.Amount = bill.Transfer.Amount;
                        currentBill.Amount = bill.Transfer.Amount;
                        currentBill.Transfer.UpdatedDate = DateTime.Now;
                        currentBill.Transfer.TransferApprovalAtt =
                            AttachmentService.CheckFileAbleToSave(bill.Transfer.TransferApprovalAttachment)
                                ? AttachmentService.SaveImg(bill.Transfer.TransferApprovalAttachment, serverPath,
                                    "Contract")
                                : currentBill.Transfer.TransferApprovalAtt;
                        currentBill.Transfer.BankStateAtt =
                            AttachmentService.CheckFileAbleToSave(bill.Transfer.BankStateAttachment)
                                ? AttachmentService.SaveImg(bill.Transfer.BankStateAttachment, serverPath, "Contract")
                                : currentBill.Transfer.BankStateAtt;
                        currentBill.Transfer.DateOfCollect = bill.Transfer.DateOfCollect;
                        break;
                    case TypeOfPayment.Cash:
                        currentBill.Cash.Amount = bill.Cash.Amount;
                        currentBill.Amount = bill.Cash.Amount;
                        currentBill.Date = bill.Cash.ReceivedDate;
                        currentBill.Cash.UpdatedDate = DateTime.Now;
                        currentBill.Cash.DateInsideAccount = bill.Cash.DateInsideAccount;
                        currentBill.Cash.ReceivedDate = bill.Cash.ReceivedDate;
                        currentBill.Cash.BankStateAtt = AttachmentService.CheckFileAbleToSave(bill.Cash.BankStateAtt)
                            ? AttachmentService.SaveImg(bill.Cash.BankStateAtt, serverPath, "Contract")
                            : currentBill.Cash.BankStateAtt;
                        currentBill.Cash.DepositRecAtt = AttachmentService.CheckFileAbleToSave(bill.Cash.DepositRecAtt)
                            ? AttachmentService.SaveImg(bill.Cash.DepositRecAtt, serverPath, "Contract")
                            : currentBill.Cash.DepositRecAtt;

                        break;
                }

                currentBill.UpdatedDate = DateTime.Now;
                currentBill.UpdatedByUser = ApplicationUserService.GetUser().Id;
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
                currentDepsoit.UpdatedByUser = ApplicationUserService.GetUser().Id;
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
            payment.StatusBadge = PaymentStatusBadgeModel.Create(payment.State, payment.Date, DateTime.Today);
            payment.Contract = result.Contract.ContractModelToViewModel();
            payment.Contract.Unit = result.Contract.Unit.UnitModelToViewModel();
            payment.Contract.Unit.Project = result.Contract.Unit.Project.ProjectModelToViewModel();
            payment.Contract.Tenant = result.Contract.Tenant.TenantModelToViewModel();
            switch (payment.TypeOfPayment)
            {
                case TypeOfPayment.BankTransfer:
                    payment.Transfer = result.Transfer.TransferModelToViewModel();
                    payment.TransferId = payment.Transfer.Id;
                    break;
                case TypeOfPayment.Cash:
                    payment.Cash = result.Cash.CashModelToViewModel();
                    payment.CashId = payment.Cash.Id;
                    break;
                case TypeOfPayment.Cheque:
                    payment.Chqeue = result.Chqeue.ChequeModelToViewModel();
                    payment.ChqeueId = payment.Chqeue.Id;
                    break;
            }

            return payment;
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
            payment.UpdatedByUser = ApplicationUserService.GetUser().Id;
            switch (payment.Contract.TypeOfPayment)
            {
                case TypeOfPayment.BankTransfer:
                    payment.Transfer.UpdatedByUser = ApplicationUserService.GetUser().Id;
                    payment.Transfer.UpdatedDate = DateTime.Now;
                    payment.Transfer.TransferApprovalAtt =
                        AttachmentService.CheckFileAbleToSave(attachment)
                            ? AttachmentService.SaveImg(attachment, mapPath,
                                "Contract")
                            : payment.Transfer.TransferApprovalAtt;
                    break;
                case TypeOfPayment.Cash:
                    payment.Cash.UpdatedByUser = ApplicationUserService.GetUser().Id;
                    payment.Cash.UpdatedDate = DateTime.Now;
                    payment.Cash.BankStateAtt =
                        AttachmentService.CheckFileAbleToSave(attachment)
                            ? AttachmentService.SaveImg(attachment, mapPath,
                                "Contract")
                            : payment.Cash.BankStateAtt;
                    break;
                case TypeOfPayment.Cheque:
                    payment.Chqeue.UpdatedByUser = ApplicationUserService.GetUser().Id;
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
            var currentBill = _unitOfWork.PaymentRepository.GetPaymnetIncludeAll(bill.Id);
            if (currentBill != null)
            {

                switch (currentBill.TypeOfPayment)
                {
                    case TypeOfPayment.Cheque:
                        currentBill.Chqeue.UpdatedDate = DateTime.Now;
                        currentBill.Chqeue.CopyAtt = AttachmentService.CheckFileAbleToSave(bill.Chqeue.CopyAttachment)
                            ? AttachmentService.SaveImg(bill.Chqeue.CopyAttachment, serverPath, "Contract")
                            : currentBill.Chqeue.CopyAtt;
                        currentBill.Chqeue.BankStateAtt =
                            AttachmentService.CheckFileAbleToSave(bill.Chqeue.BankStateAttachment)
                                ? AttachmentService.SaveImg(bill.Chqeue.BankStateAttachment, serverPath, "Contract")
                                : currentBill.Chqeue.BankStateAtt;
                        currentBill.Chqeue.DateOfCollectAtt =
                            AttachmentService.CheckFileAbleToSave(bill.Chqeue.DateOfCollectAttachment)
                                ? AttachmentService.SaveImg(bill.Chqeue.DateOfCollectAttachment, serverPath, "Contract")
                                : currentBill.Chqeue.DateOfCollectAtt;
                        break;
                    case TypeOfPayment.BankTransfer:
                        currentBill.Transfer.UpdatedDate = DateTime.Now;
                        currentBill.Transfer.TransferApprovalAtt =
                            AttachmentService.CheckFileAbleToSave(bill.Transfer.TransferApprovalAttachment)
                                ? AttachmentService.SaveImg(bill.Transfer.TransferApprovalAttachment, serverPath,
                                    "Contract")
                                : currentBill.Transfer.TransferApprovalAtt;
                        currentBill.Transfer.BankStateAtt =
                            AttachmentService.CheckFileAbleToSave(bill.Transfer.BankStateAttachment)
                                ? AttachmentService.SaveImg(bill.Transfer.BankStateAttachment, serverPath, "Contract")
                                : currentBill.Transfer.BankStateAtt;
                        break;
                    case TypeOfPayment.Cash:
                        currentBill.Cash.UpdatedDate = DateTime.Now;
                        currentBill.Cash.BankStateAtt = AttachmentService.CheckFileAbleToSave(bill.Cash.BankStateAtt)
                            ? AttachmentService.SaveImg(bill.Cash.BankStateAtt, serverPath, "Contract")
                            : currentBill.Cash.BankStateAtt;
                        currentBill.Cash.DepositRecAtt = AttachmentService.CheckFileAbleToSave(bill.Cash.DepositRecAtt)
                            ? AttachmentService.SaveImg(bill.Cash.DepositRecAtt, serverPath, "Contract")
                            : currentBill.Cash.DepositRecAtt;

                        break;
                }

                currentBill.UpdatedDate = DateTime.Now;
                currentBill.UpdatedByUser = ApplicationUserService.GetUser().Id;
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


    }
}
