using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Cheque;
using Microsoft.EntityFrameworkCore;
using System.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Services.FileStorage;
using Microsoft.Data.Sqlite;

namespace HossamFullAuth.Services.Cheques;

public class ChequeManagerService : IChequeManagerService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IBankAccountSelectionService _bankAccountSelectionService;
    private readonly IFileStorageService? _fileStorageService;
    private readonly global::HossamFullAuth.Services.Email.ITenantEmailService? _tenantEmailService;
    private readonly ILogger<ChequeManagerService> _logger;

    public ChequeManagerService(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IBankAccountSelectionService bankAccountSelectionService,
        IFileStorageService? fileStorageService = null,
        global::HossamFullAuth.Services.Email.ITenantEmailService? tenantEmailService = null,
        ILogger<ChequeManagerService>? logger = null)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _bankAccountSelectionService = bankAccountSelectionService;
        _fileStorageService = fileStorageService;
        _tenantEmailService = tenantEmailService;
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<ChequeManagerService>.Instance;
    }

    public IReadOnlyList<ViewChequeViewModel> GetAll()
    {
        var cheques = _unitOfWork.ChequeRepository.GetAllWithBankAccount();
        var related = _unitOfWork.ChequeRepository.GetRelatedRecordsForCheques(cheques.Select(cheque => cheque.Id).ToArray());
        return cheques.OrderByDescending(cheque => cheque.ReceivedDate).ThenByDescending(cheque => cheque.Id)
            .Select(cheque => MapCheque(cheque, related.GetValueOrDefault(cheque.Id) ?? []))
            .ToList();
    }

    public ChequeIndexViewModel GetIndexPage(DateTime asOf)
    {
        var cheques = GetAll();
        foreach (var cheque in cheques)
            cheque.IsReadyForBank = IsEligible(cheque, asOf.Date);
        return new ChequeIndexViewModel(
            cheques,
            cheques.Count,
            cheques.Count(cheque => cheque.ReceivedDate.AddMonths(6) >= asOf),
            cheques.Sum(cheque => cheque.Amount),
            Enum.GetValues<ChequeStatus>()
                .Select(status => new ChequeStatusSummaryViewModel(
                    status,
                    cheques.Count(cheque => cheque.Status == status),
                    cheques.Where(cheque => cheque.Status == status).Sum(cheque => cheque.Amount)))
                .ToList(),
            cheques.Where(cheque => cheque.IsReadyForBank).ToList());
    }

    public ViewChequeViewModel? Get(int id)
    {
        var cheque = _unitOfWork.ChequeRepository.Get(id);
        if (cheque == null || cheque.IsDeleted) return null;

        var viewModel = MapCheque(cheque);
        viewModel.IsReadyForBank = IsEligible(viewModel, DateTime.Today);
        return viewModel;
    }

    public ChequeSettlementJournalViewModel? GetSettlement(int chequeId)
    {
        var settlement = _unitOfWork.ChequeSettlementJournalRepository.GetByChequeId(chequeId);
        return settlement == null
            ? null
            : new ChequeSettlementJournalViewModel(
                settlement.Id,
                settlement.ChequeId,
                settlement.PaymentId,
                settlement.BankAccountId,
                settlement.BankAccount.AccountName,
                settlement.Amount,
                settlement.SettlementType,
                settlement.SettlementDate,
                settlement.CreateDate);
    }

    private ViewChequeViewModel MapCheque(Cheque cheque, IReadOnlyList<ChequeRelatedRecordRow>? relatedRecords = null)
    {
        var viewModel = cheque.ChequeModelToViewModel();
        var related = relatedRecords ?? _unitOfWork.ChequeRepository.GetRelatedRecords(cheque.Id);
        viewModel.RelatedRecords = related.Select(record => new ChequeRelatedRecordViewModel(
            record.PaymentId, record.ContractId, record.ContractReference, record.TenantId,
            record.TenantName, record.ProjectName, record.UnitName, record.DueDate)).ToList();
        viewModel.DueDate = related.Where(record => record.DueDate.HasValue)
            .Select(record => record.DueDate).OrderBy(date => date).FirstOrDefault();
        viewModel.PayerName = string.Join(", ", related.Select(record => record.TenantName)
            .Where(name => !string.IsNullOrWhiteSpace(name)).Distinct());

        var settlements = (cheque.Settlements ?? [])
            .Where(s => !s.IsDeleted)
            .OrderByDescending(s => s.PaymentDate)
            .ThenByDescending(s => s.Id)
            .ToList();
        viewModel.Settlements = settlements
            .Select(s => new ChequeSettlementItemViewModel(
                s.Id,
                s.Method,
                s.Status,
                s.Amount,
                s.PaymentDate,
                s.ClearedDate,
                s.TargetBankAccountId,
                s.TargetBankAccount?.AccountName ?? string.Empty,
                s.TransferReference,
                s.ReceiptNumber,
                s.ReplacementChequeId,
                s.ReplacementCheque?.ChequeNo ?? string.Empty,
                s.ReplacementCheque?.Status,
                s.DepositAttemptNumber,
                !string.IsNullOrWhiteSpace(s.ProofAttachment),
                s.Notes))
            .ToList();

        var dueByReplacementId = settlements
            .Where(s => s.ReplacementChequeId.HasValue)
            .ToDictionary(s => s.ReplacementChequeId!.Value, s => (DateTime?)s.PaymentDate);

        viewModel.ReplacementCheques = (cheque.ReplacementCheques ?? [])
            .Where(r => !r.IsDeleted)
            .OrderByDescending(r => r.Id)
            .Select(r => new ChequeReplacementLinkViewModel(
                r.Id,
                r.ChequeNo,
                r.BankName,
                r.Amount,
                r.Status,
                dueByReplacementId.GetValueOrDefault(r.Id)))
            .ToList();

        var totalSettled = settlements
            .Where(s => s.Status == ChequeSettlementStatus.Cleared && s.Method != ChequeSettlementMethod.Redeposit)
            .Sum(s => s.Amount);
        var pendingReplacement = settlements
            .Where(s => s.Status == ChequeSettlementStatus.Pending && s.Method == ChequeSettlementMethod.ReplacementCheque)
            .Sum(s => s.Amount);

        viewModel.TotalSettled = totalSettled;
        viewModel.PendingReplacementTotal = pendingReplacement;
        viewModel.RemainingBalance = Math.Max(0m, cheque.Amount + cheque.BounceFee - totalSettled);
        viewModel.AvailableToAllocate = Math.Max(0m, viewModel.RemainingBalance - pendingReplacement);
        return viewModel;
    }

    private static bool IsEligible(ViewChequeViewModel cheque, DateTime asOf) =>
        cheque.Status == ChequeStatus.Received
        && !cheque.ChequeBankBatchId.HasValue
        && cheque.ReceivedDate.Date <= asOf
        && (!cheque.DueDate.HasValue || cheque.DueDate.Value.Date <= asOf.AddDays(30));

    public int? Create(CreateChequeViewModel viewModel)
    {
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(_currentUser.UserId))
        {
            return null;
        }

        var cheque = viewModel.ChequeViewModelToModel();
        cheque.CopyAtt ??= string.Empty;
        cheque.DateOfCollectAtt ??= string.Empty;
        cheque.BankStateAtt ??= string.Empty;
        cheque.Status = ChequeStatus.Received;
        cheque.DateInsideAccount = null;
        cheque.DateOfCollect = null;
        cheque.ReturnedDate = null;
        cheque.ReturnReason = string.Empty;
        cheque.BankAccountsId = null;
        cheque.CreatedByUser = _currentUser.UserId;
        cheque.UpdatedByUser = _currentUser.UserId;

        _unitOfWork.ChequeRepository.Add(cheque);
        _unitOfWork.CommitChanges();
        return cheque.Id;
    }

    public bool Edit(ViewChequeViewModel viewModel)
    {
        var cheque = _unitOfWork.ChequeRepository.Get(viewModel.Id);
        if (cheque == null || cheque.IsDeleted || cheque.Status != ChequeStatus.Received)
        {
            return false;
        }

        if (cheque.OriginalChequeId.HasValue && cheque.Amount != viewModel.Amount)
        {
            return false;
        }

        var paymentLinks = _unitOfWork.ChequeRepository.GetFinancialLinks(cheque.Id).Payments;
        if (paymentLinks.Count > 1
            || paymentLinks.Count == 1 && paymentLinks[0].Amount != viewModel.Amount)
        {
            return false;
        }

        cheque.BankName = viewModel.BankName ?? string.Empty;
        cheque.ChequeNo = viewModel.ChequeNo ?? string.Empty;
        cheque.ReceivedDate = viewModel.ReceivedDate;
        cheque.Amount = viewModel.Amount;

        // Attachment fields are intentionally preserved. The current compatibility
        // shim does not provide a functional upload implementation for this module.
        try
        {
            _unitOfWork.ChequeRepository.SetOriginalVersion(cheque, viewModel.Version);
            _unitOfWork.ChequeRepository.Edit(cheque);
            _unitOfWork.CommitChanges();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public ChequeWorkflowViewModel? GetWorkflow(
        int id,
        ChequeWorkflowOperation operation,
        DateTime asOfDate)
    {
        var cheque = _unitOfWork.ChequeRepository.Get(id);
        if (cheque == null || cheque.IsDeleted || !CanTransition(cheque.Status, operation))
            return null;

        var financialLinks = _unitOfWork.ChequeRepository.GetFinancialLinks(id);
        Guid? linkedPaymentVersion = financialLinks.Payments.Count == 1
            ? financialLinks.Payments[0].Version
            : null;
        if (!linkedPaymentVersion.HasValue && cheque.OriginalChequeId.HasValue)
        {
            var originalLinks = _unitOfWork.ChequeRepository.GetFinancialLinks(cheque.OriginalChequeId.Value);
            if (originalLinks.Payments.Count == 1)
                linkedPaymentVersion = originalLinks.Payments[0].Version;
        }
        var bankAccount = cheque.BankAccountsId.HasValue
            ? _unitOfWork.BankAccountRepository.Get(cheque.BankAccountsId.Value)
            : null;

        return new ChequeWorkflowViewModel
        {
            Id = cheque.Id,
            Version = cheque.Version,
            LinkedPaymentVersion = linkedPaymentVersion,
            BankAccountVersion = bankAccount?.Version,
            ChequeNo = cheque.ChequeNo,
            Amount = cheque.Amount,
            CurrentStatus = cheque.Status,
            Operation = operation,
            OperationDate = asOfDate.Date,
            BounceFee = cheque.BounceFee,
            ReturnNotes = cheque.ReturnNotes,
            DepositAttemptCount = cheque.DepositAttemptCount,
            BankAccountId = cheque.BankAccountsId,
            BankAccountName = bankAccount?.AccountName ?? string.Empty,
            BankAccounts = _bankAccountSelectionService.GetAll()
        };
    }

    public ChequeOperationResult SendToBank(ChequeWorkflowViewModel viewModel)
    {
        var result = CreateBankBatch(new CreateChequeBankBatchViewModel
        {
            BankReceiptAttachment = viewModel.ProofAttachment,
            ChequeIds = [viewModel.Id],
            ChequeVersions = new Dictionary<int, Guid> { [viewModel.Id] = viewModel.Version },
            BankAccountId = viewModel.BankAccountId,
            SubmissionDate = viewModel.OperationDate
        });
        return new ChequeOperationResult(result.Status, result.Error);
    }

    public ChequeOperationResult MarkWithdrawn(ChequeWorkflowViewModel viewModel) =>
        Transition(viewModel, ChequeWorkflowOperation.Withdraw);

    public ChequeOperationResult MarkReturned(ChequeWorkflowViewModel viewModel)
    {
        var result = Transition(viewModel, ChequeWorkflowOperation.Return);
        if (!result.Succeeded) return result;
        // Notify only after the return transaction has committed and been disposed.
        try
        {
            if (_tenantEmailService == null) return result;
            var notification = _tenantEmailService.SendChequeReturnedAsync(viewModel.Id).GetAwaiter().GetResult();
            return notification.Succeeded || notification.Skipped ? result
                : result with { NotificationWarning = notification.Message };
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Cheque {ChequeId} was returned but tenant notification failed", viewModel.Id);
            return result with { NotificationWarning = "The return was saved, but the tenant email could not be sent. Check the email configuration." };
        }
    }

    public SettleReturnedChequeViewModel? GetSettleReturned(int chequeId, DateTime asOfDate)
    {
        var cheque = _unitOfWork.ChequeRepository.Get(chequeId);
        if (cheque == null || cheque.IsDeleted || cheque.Status != ChequeStatus.Returned)
            return null;

        var mapped = MapCheque(cheque);
        var financialLinks = _unitOfWork.ChequeRepository.GetFinancialLinks(chequeId);
        var linkedPaymentVersion = financialLinks.Payments.Count == 1
            ? (Guid?)financialLinks.Payments[0].Version
            : null;

        var accounts = _bankAccountSelectionService.GetAll();
        var defaultBankAccountId = cheque.BankAccountsId.HasValue && accounts.Any(a => a.Id == cheque.BankAccountsId.Value)
            ? cheque.BankAccountsId
            : accounts.FirstOrDefault()?.Id;
        var defaultBankAccountName = accounts.FirstOrDefault(a => a.Id == defaultBankAccountId)?.AccountName
            ?? cheque.BankAccounts?.AccountName
            ?? string.Empty;

        var cashAccount = accounts.FirstOrDefault(a =>
                a.AccountName.Contains("Cash", StringComparison.OrdinalIgnoreCase)
                || a.AccountName.Contains("Office", StringComparison.OrdinalIgnoreCase))
            ?? accounts.FirstOrDefault(a => a.Id == defaultBankAccountId);

        var canRedeposit = mapped.TotalSettled == 0m && mapped.PendingReplacementTotal == 0m;
        var defaultAmount = mapped.AvailableToAllocate > 0m ? (decimal?)mapped.AvailableToAllocate : null;

        return new SettleReturnedChequeViewModel
        {
            ChequeId = cheque.Id,
            ChequeVersion = cheque.Version,
            LinkedPaymentVersion = linkedPaymentVersion,
            ChequeNo = cheque.ChequeNo,
            BankName = cheque.BankName,
            OriginalAmount = cheque.Amount,
            BounceFee = cheque.BounceFee,
            TotalDue = mapped.TotalDue,
            TotalSettled = mapped.TotalSettled,
            PendingReplacementTotal = mapped.PendingReplacementTotal,
            RemainingBalance = mapped.RemainingBalance,
            AvailableToAllocate = mapped.AvailableToAllocate,
            DepositAttemptCount = Math.Max(1, cheque.DepositAttemptCount),
            ReturnedDate = cheque.ReturnedDate,
            ReturnReason = cheque.ReturnReason,
            ReturnNotes = cheque.ReturnNotes,
            DefaultBankAccountId = defaultBankAccountId,
            DefaultBankAccountName = defaultBankAccountName,
            DefaultCashAccountId = cashAccount?.Id ?? defaultBankAccountId,
            DefaultCashAccountName = cashAccount?.AccountName ?? defaultBankAccountName,
            CanRedeposit = canRedeposit,
            Method = ChequeSettlementMethod.BankTransfer,
            Amount = defaultAmount,
            PaymentDate = asOfDate.Date,
            TargetBankAccountId = defaultBankAccountId,
            ReplacementBankName = cheque.BankName,
            ReplacementDueDate = asOfDate.Date,
            ExistingSettlements = mapped.Settlements,
            BankAccounts = accounts
        };
    }

    public ChequeOperationResult SettleReturned(SettleReturnedChequeViewModel viewModel)
    {
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(_currentUser.UserId))
            return new ChequeOperationResult(ChequeOperationStatus.ValidationFailed, "An authenticated user is required.");

        string? newAttachment = null;
        var attachmentCommitted = false;
        using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            ChequeOperationResult Fail(ChequeOperationStatus status, string? error = null)
            {
                transaction.Rollback();
                return new ChequeOperationResult(status, error);
            }

            var cheque = _unitOfWork.ChequeRepository.Get(viewModel.ChequeId);
            if (cheque == null || cheque.IsDeleted)
                return Fail(ChequeOperationStatus.NotFound);
            if (cheque.Status == ChequeStatus.HeldForLegal)
                return Fail(
                    ChequeOperationStatus.InvalidTransition,
                    "This cheque is held for legal proceedings and must be managed from the Legal Cases Report.");
            if (cheque.Status != ChequeStatus.Returned)
                return Fail(
                    ChequeOperationStatus.InvalidTransition,
                    $"Cheque {cheque.ChequeNo} is currently {StatusLabel(cheque.Status)} and cannot be settled as a returned cheque.");

            var links = _unitOfWork.ChequeRepository.GetFinancialLinks(cheque.Id);
            var sourceCount = links.Payments.Count + links.DepositCount + links.RefundCount;
            if (links.Payments.Count > 1 || links.DepositCount > 1 || links.RefundCount > 1 || sourceCount > 1)
                return Fail(ChequeOperationStatus.ValidationFailed,
                    "This cheque is linked to multiple financial records and requires integrity reconciliation before settlement.");

            Models.Entities.Payment? linkedPayment = links.Payments.SingleOrDefault();
            if (linkedPayment != null)
            {
                if (linkedPayment.TypeOfPayment != TypeOfPayment.Cheque || linkedPayment.ChqeueId != cheque.Id)
                    return Fail(ChequeOperationStatus.ValidationFailed,
                        "The linked Payment does not match this cheque and cannot be settled automatically.");
                if (linkedPayment.State != State.BouncePayment)
                    return Fail(ChequeOperationStatus.ValidationFailed,
                        "The linked Payment is not in the expected bounced state. Reconcile before settling.");
                if (linkedPayment.WorkflowGeneration != PaymentWorkflowGeneration.V2)
                    return Fail(ChequeOperationStatus.ValidationFailed,
                        "Legacy payments must be processed through Financial Reconciliation.");
                if (!viewModel.LinkedPaymentVersion.HasValue)
                    return Fail(ChequeOperationStatus.ConcurrencyConflict,
                        "Reload the cheque before settling its linked Payment.");
                _unitOfWork.PaymentRepository.SetOriginalVersion(linkedPayment, viewModel.LinkedPaymentVersion.Value);
            }

            _unitOfWork.ChequeRepository.SetOriginalVersion(cheque, viewModel.ChequeVersion);

            var settlements = _unitOfWork.ChequeSettlementRepository.GetByChequeId(cheque.Id);
            var totalCleared = settlements
                .Where(s => s.Status == ChequeSettlementStatus.Cleared && s.Method != ChequeSettlementMethod.Redeposit)
                .Sum(s => s.Amount);
            var pendingReplacement = settlements
                .Where(s => s.Status == ChequeSettlementStatus.Pending && s.Method == ChequeSettlementMethod.ReplacementCheque)
                .Sum(s => s.Amount);
            var totalDue = cheque.Amount + cheque.BounceFee;
            var remainingBalance = Math.Max(0m, totalDue - totalCleared);
            var availableToAllocate = Math.Max(0m, remainingBalance - pendingReplacement);

            var activeAccounts = _bankAccountSelectionService.GetAll();
            var userId = _currentUser.UserId!;
            var notes = viewModel.Notes?.Trim() ?? string.Empty;

            switch (viewModel.Method)
            {
                case ChequeSettlementMethod.BankTransfer:
                case ChequeSettlementMethod.Cash:
                {
                    if (!viewModel.PaymentDate.HasValue)
                        return Fail(ChequeOperationStatus.ValidationFailed, "Select the payment date.");
                    var paymentDate = viewModel.PaymentDate.Value.Date;
                    if (cheque.ReturnedDate.HasValue && paymentDate < cheque.ReturnedDate.Value.Date)
                        return Fail(ChequeOperationStatus.ValidationFailed, "Settlement payment date cannot be before the cheque return date.");
                    if (!viewModel.Amount.HasValue || viewModel.Amount.Value <= 0m)
                        return Fail(ChequeOperationStatus.ValidationFailed, "Settlement amount must be greater than zero.");
                    var amount = viewModel.Amount.Value;
                    if (amount > availableToAllocate)
                        return Fail(ChequeOperationStatus.ValidationFailed,
                            $"Settlement amount (AED {amount:N2}) exceeds the remaining allocatable balance (AED {availableToAllocate:N2}).");

                    if (viewModel.Method == ChequeSettlementMethod.BankTransfer
                        && string.IsNullOrWhiteSpace(viewModel.TransferReference))
                    {
                        return Fail(ChequeOperationStatus.ValidationFailed, "Enter the bank transfer reference.");
                    }

                    if (viewModel.Method == ChequeSettlementMethod.Cash
                        && string.IsNullOrWhiteSpace(viewModel.ReceiptNumber))
                    {
                        return Fail(ChequeOperationStatus.ValidationFailed, "Enter the cash receipt number.");
                    }

                    var accountId = viewModel.TargetBankAccountId ?? cheque.BankAccountsId;
                    if (!accountId.HasValue || !activeAccounts.Any(a => a.Id == accountId.Value))
                        return Fail(ChequeOperationStatus.ValidationFailed, "Select an active target account.");

                    var targetAccount = _unitOfWork.BankAccountRepository.Get(accountId.Value);
                    if (targetAccount == null || targetAccount.IsDeleted)
                        return Fail(ChequeOperationStatus.ValidationFailed, "The selected target account is no longer available.");

                    newAttachment = SaveProof(viewModel.ProofAttachment, "cheque-settlement-proofs");

                    var settlement = new ChequeSettlement
                    {
                        Cheque = cheque,
                        ChequeId = cheque.Id,
                        Payment = linkedPayment,
                        PaymentId = linkedPayment?.Id,
                        Method = viewModel.Method,
                        Status = ChequeSettlementStatus.Cleared,
                        Amount = amount,
                        PaymentDate = paymentDate,
                        ClearedDate = paymentDate,
                        TargetBankAccount = targetAccount,
                        TargetBankAccountId = targetAccount.Id,
                        TransferReference = viewModel.Method == ChequeSettlementMethod.BankTransfer
                            ? viewModel.TransferReference!.Trim()
                            : string.Empty,
                        ReceiptNumber = viewModel.Method == ChequeSettlementMethod.Cash
                            ? viewModel.ReceiptNumber!.Trim()
                            : string.Empty,
                        ProofAttachment = newAttachment ?? string.Empty,
                        Notes = notes,
                        RequiresBankAccountTransaction = true,
                        CreatedByUser = userId,
                        UpdatedByUser = userId
                    };
                    _unitOfWork.ChequeSettlementRepository.Add(settlement);

                    var balanceBefore = targetAccount.AccountValue;
                    targetAccount.AccountValue += amount;
                    _unitOfWork.BankAccountRepository.Edit(targetAccount);

                    var isTransfer = viewModel.Method == ChequeSettlementMethod.BankTransfer;
                    _unitOfWork.BankAccountTransactionRepository.Add(new BankAccountTransaction
                    {
                        BankAccount = targetAccount,
                        BankAccountId = targetAccount.Id,
                        TransactionType = isTransfer
                            ? BankAccountTransactionType.ReturnedChequeTransferSettlement
                            : BankAccountTransactionType.ReturnedChequeCashSettlement,
                        Direction = BankAccountTransactionDirection.Credit,
                        Amount = amount,
                        BalanceBefore = balanceBefore,
                        BalanceAfter = targetAccount.AccountValue,
                        TransactionDate = paymentDate,
                        Description = isTransfer
                            ? $"Returned cheque {cheque.ChequeNo} settlement via bank transfer ({settlement.TransferReference})"
                            : $"Returned cheque {cheque.ChequeNo} settlement via cash (Receipt #{settlement.ReceiptNumber})",
                        Payment = linkedPayment,
                        PaymentId = linkedPayment?.Id,
                        Cheque = cheque,
                        ChequeId = cheque.Id,
                        ChequeSettlement = settlement,
                        CreatedByUser = userId,
                        UpdatedByUser = userId
                    });

                    var newTotalCleared = totalCleared + amount;
                    if (newTotalCleared >= totalDue)
                    {
                        cheque.Status = ChequeStatus.Settled;
                        _unitOfWork.ChequeRepository.Edit(cheque);
                        if (linkedPayment != null)
                        {
                            linkedPayment.State = State.ClearPayment;
                            _unitOfWork.PaymentRepository.Edit(linkedPayment);
                        }
                    }

                    break;
                }

                case ChequeSettlementMethod.ReplacementCheque:
                {
                    if (!viewModel.Amount.HasValue || viewModel.Amount.Value <= 0m)
                        return Fail(ChequeOperationStatus.ValidationFailed, "Replacement cheque amount must be greater than zero.");
                    var amount = viewModel.Amount.Value;
                    if (amount > availableToAllocate)
                        return Fail(ChequeOperationStatus.ValidationFailed,
                            $"Replacement cheque amount (AED {amount:N2}) exceeds the remaining allocatable balance (AED {availableToAllocate:N2}).");
                    if (string.IsNullOrWhiteSpace(viewModel.ReplacementChequeNo))
                        return Fail(ChequeOperationStatus.ValidationFailed, "Enter the replacement cheque number.");
                    if (string.IsNullOrWhiteSpace(viewModel.ReplacementBankName))
                        return Fail(ChequeOperationStatus.ValidationFailed, "Enter the replacement cheque issuing bank.");
                    if (!viewModel.ReplacementDueDate.HasValue)
                        return Fail(ChequeOperationStatus.ValidationFailed, "Select the replacement cheque due date.");
                    if (cheque.BankAccountsId.HasValue && !activeAccounts.Any(a => a.Id == cheque.BankAccountsId.Value))
                        return Fail(ChequeOperationStatus.ValidationFailed, "The cheque's Project Bank Account is not active.");

                    var dueDate = viewModel.ReplacementDueDate.Value.Date;
                    var receivedDate = viewModel.PaymentDate?.Date ?? (dueDate < DateTime.Today ? dueDate : DateTime.Today);
                    if (receivedDate > dueDate) receivedDate = dueDate;
                    newAttachment = SaveProof(viewModel.ProofAttachment, "cheque-settlement-proofs");

                    var replacementCheque = new Cheque
                    {
                        ChequeNo = viewModel.ReplacementChequeNo.Trim(),
                        BankName = viewModel.ReplacementBankName.Trim(),
                        Amount = amount,
                        ReceivedDate = receivedDate,
                        DateInsideAccount = null,
                        DateOfCollect = null,
                        ReturnedDate = null,
                        ReturnReason = string.Empty,
                        BounceFee = 0m,
                        ReturnNotes = string.Empty,
                        DepositAttemptCount = 0,
                        CopyAtt = newAttachment ?? string.Empty,
                        DateOfCollectAtt = string.Empty,
                        BankStateAtt = string.Empty,
                        ReturnProofAtt = string.Empty,
                        Status = ChequeStatus.Received,
                        BankAccountsId = cheque.BankAccountsId,
                        OriginalChequeId = cheque.Id,
                        CreatedByUser = userId,
                        UpdatedByUser = userId
                    };
                    _unitOfWork.ChequeRepository.Add(replacementCheque);

                    var settlement = new ChequeSettlement
                    {
                        Cheque = cheque,
                        ChequeId = cheque.Id,
                        Payment = linkedPayment,
                        PaymentId = linkedPayment?.Id,
                        Method = ChequeSettlementMethod.ReplacementCheque,
                        Status = ChequeSettlementStatus.Pending,
                        Amount = amount,
                        PaymentDate = dueDate,
                        TargetBankAccountId = cheque.BankAccountsId,
                        ReplacementCheque = replacementCheque,
                        ProofAttachment = newAttachment ?? string.Empty,
                        Notes = notes,
                        RequiresBankAccountTransaction = false,
                        CreatedByUser = userId,
                        UpdatedByUser = userId
                    };
                    _unitOfWork.ChequeSettlementRepository.Add(settlement);
                    break;
                }

                case ChequeSettlementMethod.Redeposit:
                {
                    if (totalCleared > 0m || pendingReplacement > 0m)
                        return Fail(ChequeOperationStatus.ValidationFailed,
                            "Cannot re-deposit the same cheque after partial payments or replacement cheques have been recorded.");
                    if (!viewModel.PaymentDate.HasValue)
                        return Fail(ChequeOperationStatus.ValidationFailed, "Select the re-deposit date.");
                    var redepositDate = viewModel.PaymentDate.Value.Date;
                    if (cheque.ReturnedDate.HasValue && redepositDate < cheque.ReturnedDate.Value.Date)
                        return Fail(ChequeOperationStatus.ValidationFailed, "Re-deposit date cannot be before the cheque return date.");
                    if (!cheque.BankAccountsId.HasValue || !activeAccounts.Any(a => a.Id == cheque.BankAccountsId.Value))
                        return Fail(ChequeOperationStatus.ValidationFailed, "The cheque's Project Bank Account is not active.");
                    if (cheque.BankBatch != null && cheque.BankBatch.BankAccountsId != cheque.BankAccountsId)
                        return Fail(ChequeOperationStatus.ValidationFailed,
                            "The cheque and submission batch reference different bank accounts.");

                    newAttachment = SaveProof(viewModel.ProofAttachment, "cheque-settlement-proofs");

                    cheque.Status = ChequeStatus.SentToBank;
                    cheque.DateInsideAccount = redepositDate;
                    cheque.DateOfCollect = null;
                    cheque.DepositAttemptCount = Math.Max(1, cheque.DepositAttemptCount) + 1;
                    _unitOfWork.ChequeRepository.Edit(cheque);

                    if (linkedPayment != null)
                    {
                        linkedPayment.State = State.PendingPayment;
                        _unitOfWork.PaymentRepository.Edit(linkedPayment);
                    }

                    var settlement = new ChequeSettlement
                    {
                        Cheque = cheque,
                        ChequeId = cheque.Id,
                        Payment = linkedPayment,
                        PaymentId = linkedPayment?.Id,
                        Method = ChequeSettlementMethod.Redeposit,
                        Status = ChequeSettlementStatus.Pending,
                        Amount = cheque.Amount,
                        PaymentDate = redepositDate,
                        TargetBankAccountId = cheque.BankAccountsId,
                        DepositAttemptNumber = cheque.DepositAttemptCount,
                        ProofAttachment = newAttachment ?? string.Empty,
                        Notes = notes,
                        RequiresBankAccountTransaction = false,
                        CreatedByUser = userId,
                        UpdatedByUser = userId
                    };
                    _unitOfWork.ChequeSettlementRepository.Add(settlement);
                    break;
                }

                default:
                    return Fail(ChequeOperationStatus.ValidationFailed, "Select a valid settlement method.");
            }

            _unitOfWork.ChequeRepository.Edit(cheque);
            _unitOfWork.CommitChanges();
            transaction.Commit();
            attachmentCommitted = true;
            return new ChequeOperationResult(ChequeOperationStatus.Succeeded);
        }
        catch (FileValidationException exception)
        {
            transaction.Rollback();
            return new ChequeOperationResult(ChequeOperationStatus.ValidationFailed, exception.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return new ChequeOperationResult(
                ChequeOperationStatus.ConcurrencyConflict,
                "The cheque, linked Payment, or target Bank Account changed. Nothing was saved; reload and try again.");
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            return new ChequeOperationResult(
                ChequeOperationStatus.ValidationFailed,
                "The settlement could not be saved. Nothing was processed.");
        }
        finally
        {
            if (!attachmentCommitted && newAttachment != null) _fileStorageService?.Delete(newAttachment);
        }
    }

    public CreateChequeBankBatchViewModel? GetCreateBankBatch(
        IReadOnlyCollection<int> chequeIds,
        DateTime asOfDate)
    {
        var ids = chequeIds.Where(id => id > 0).Distinct().ToArray();
        if (ids.Length == 0) return null;

        var cheques = GetAll().Where(cheque => ids.Contains(cheque.Id)).ToList();
        if (cheques.Count != ids.Length || cheques.Any(cheque => !IsEligible(cheque, asOfDate.Date)))
            return null;
        var bankAccountIds = cheques.Select(cheque => cheque.BankAccountsId).Distinct().ToArray();
        if (bankAccountIds.Length != 1 || !bankAccountIds[0].HasValue)
            return null;

        return new CreateChequeBankBatchViewModel
        {
            ChequeIds = ids,
            ChequeVersions = cheques.ToDictionary(cheque => cheque.Id, cheque => cheque.Version),
            BankAccountId = bankAccountIds[0],
            BankAccountName = cheques[0].BankAccountName,
            SubmissionDate = asOfDate.Date,
            Cheques = cheques.Select(cheque => new ChequeBankBatchLineViewModel(
                cheque.Id, cheque.ChequeNo ?? string.Empty, cheque.PayerName,
                cheque.BankName ?? string.Empty,
                cheque.DueDate, cheque.Amount, cheque.Status)).ToList(),
            BankAccounts = _bankAccountSelectionService.GetAll()
        };
    }

    public ChequeBankBatchOperationResult CreateBankBatch(CreateChequeBankBatchViewModel viewModel)
    {
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(_currentUser.UserId))
            return new ChequeBankBatchOperationResult(ChequeOperationStatus.ValidationFailed, Error: "An authenticated user is required.");
        var submittedIds = viewModel.ChequeIds ?? [];
        if (submittedIds.Length == 0)
            return new ChequeBankBatchOperationResult(ChequeOperationStatus.ValidationFailed, Error: "Select at least one eligible cheque.");
        if (submittedIds.Any(id => id <= 0)
            || submittedIds.Distinct().Count() != submittedIds.Length)
            return new ChequeBankBatchOperationResult(ChequeOperationStatus.ValidationFailed,
                Error: "Each selected cheque must appear exactly once. Nothing was submitted.");
        var ids = submittedIds.ToArray();
        var submittedVersions = viewModel.ChequeVersions ?? [];
        if (submittedVersions.Count != ids.Length
            || submittedVersions.Keys.Any(id => !ids.Contains(id))
            || ids.Any(id => !submittedVersions.TryGetValue(id, out var version)
                             || version == Guid.Empty))
        {
            return new ChequeBankBatchOperationResult(ChequeOperationStatus.ConcurrencyConflict,
                Error: "Every selected cheque must include its current version. Nothing was submitted; reload and try again.");
        }
        if (!viewModel.SubmissionDate.HasValue)
            return new ChequeBankBatchOperationResult(ChequeOperationStatus.ValidationFailed, Error: "Select the submission date.");
        string? newAttachment = null;
        var attachmentCommitted = false;
        using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var cheques = _unitOfWork.ChequeRepository.GetTrackedForBankBatch(ids);
            if (cheques.Count != ids.Length)
                return new ChequeBankBatchOperationResult(ChequeOperationStatus.NotFound);
            var submissionDate = viewModel.SubmissionDate.Value.Date;
            foreach (var cheque in cheques)
            {
                var mapped = MapCheque(cheque);
                if (!IsEligible(mapped, submissionDate))
                    return new ChequeBankBatchOperationResult(ChequeOperationStatus.InvalidTransition,
                        Error: $"Cheque {cheque.ChequeNo} is no longer eligible for bank submission.");
            }
            if (cheques.Any(cheque => cheque.Version != submittedVersions[cheque.Id]))
                return new ChequeBankBatchOperationResult(ChequeOperationStatus.ConcurrencyConflict,
                    Error: "One or more cheques changed after selection. Reload and try again.");

            var assignedAccountIds = cheques.Select(cheque => cheque.BankAccountsId).Distinct().ToArray();
            int bankAccountId;
            if (assignedAccountIds.Length == 1 && assignedAccountIds[0] is int assignedBankAccountId)
            {
                bankAccountId = assignedBankAccountId;
            }
            else if (assignedAccountIds.Length == 1
                     && !assignedAccountIds[0].HasValue
                     && viewModel.BankAccountId.HasValue)
            {
                // Compatibility for legacy standalone cheques. Payment cheques always
                // arrive with their Project Bank Account already assigned.
                bankAccountId = viewModel.BankAccountId.Value;
            }
            else
            {
                return new ChequeBankBatchOperationResult(ChequeOperationStatus.ValidationFailed,
                    Error: "Selected cheques must reference the same Project Bank Account.");
            }
            if (!_bankAccountSelectionService.GetAll().Any(account => account.Id == bankAccountId))
                return new ChequeBankBatchOperationResult(ChequeOperationStatus.ValidationFailed,
                    Error: "The Project Bank Account assigned to these cheques is not active.");

            foreach (var cheque in cheques)
                _unitOfWork.ChequeRepository.SetOriginalVersion(cheque, submittedVersions[cheque.Id]);

            newAttachment = SaveProof(viewModel.BankReceiptAttachment, "cheque-bank-receipts");
            var batch = new ChequeBankBatch
            {
                BatchNumber = $"PENDING-{Guid.NewGuid():N}",
                SubmissionDate = submissionDate,
                BankAccountsId = bankAccountId,
                Notes = viewModel.Notes?.Trim() ?? string.Empty,
                BankReceiptReference = string.Empty,
                BankReceiptAttachment = newAttachment ?? string.Empty,
                CreatedByUser = _currentUser.UserId,
                UpdatedByUser = _currentUser.UserId
            };
            _unitOfWork.ChequeBankBatchRepository.Add(batch);
            _unitOfWork.CommitChanges();
            batch.BatchNumber = $"CHQ-BATCH-{submissionDate:yyyy}-{batch.Id:D5}";

            foreach (var cheque in cheques)
            {
                cheque.Status = ChequeStatus.SentToBank;
                cheque.DateInsideAccount = submissionDate;
                cheque.DateOfCollect = null;
                cheque.ReturnedDate = null;
                cheque.ReturnReason = string.Empty;
                cheque.DepositAttemptCount = Math.Max(0, cheque.DepositAttemptCount) + 1;
                cheque.BankAccountsId = batch.BankAccountsId;
                cheque.ChequeBankBatchId = batch.Id;
            }

            _unitOfWork.CommitChanges();
            transaction.Commit();
            attachmentCommitted = true;
            return new ChequeBankBatchOperationResult(ChequeOperationStatus.Succeeded, batch.Id);
        }
        catch (FileValidationException exception)
        {
            transaction.Rollback();
            return new ChequeBankBatchOperationResult(ChequeOperationStatus.ValidationFailed, Error: exception.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return new ChequeBankBatchOperationResult(ChequeOperationStatus.ConcurrencyConflict,
                Error: "One or more cheques changed during submission. Nothing was submitted.");
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            return new ChequeBankBatchOperationResult(ChequeOperationStatus.ValidationFailed,
                Error: "The batch could not be saved. Nothing was submitted.");
        }
        finally
        {
            if (!attachmentCommitted && newAttachment != null) _fileStorageService?.Delete(newAttachment);
        }
    }

    public IReadOnlyList<ChequeBankBatchListItemViewModel> GetBankBatches() =>
        _unitOfWork.ChequeBankBatchRepository.GetAllWithDetails()
            .Select(batch =>
            {
                var details = MapBatch(batch);
                return new ChequeBankBatchListItemViewModel(batch.Id, batch.BatchNumber,
                    batch.SubmissionDate, batch.BankAccounts.AccountName,
                    details.ChequeCount, details.TotalAmount, details.Status);
            }).ToList();

    public ChequeBankBatchDetailsViewModel? GetBankBatch(int id)
    {
        var batch = _unitOfWork.ChequeBankBatchRepository.GetWithDetails(id);
        return batch == null ? null : MapBatch(batch);
    }

    public ChequeBankBatchReceiptUpdateViewModel? GetBankReceipt(int id)
    {
        var batch = _unitOfWork.ChequeBankBatchRepository.GetWithDetails(id);
        return batch == null ? null : new ChequeBankBatchReceiptUpdateViewModel
        {
            Id = batch.Id,
            Version = batch.Version,
            BatchNumber = batch.BatchNumber,
            BankReceiptReference = batch.BankReceiptReference,
            BankReceiptDate = batch.BankReceiptDate,
            Notes = batch.Notes,
            HasExistingAttachment = !string.IsNullOrWhiteSpace(batch.BankReceiptAttachment)
        };
    }

    public ChequeOperationResult UpdateBankReceipt(ChequeBankBatchReceiptUpdateViewModel viewModel)
    {
        var batch = _unitOfWork.ChequeBankBatchRepository.GetWithDetails(viewModel.Id);
        if (batch == null) return new ChequeOperationResult(ChequeOperationStatus.NotFound);
        if (viewModel.BankReceiptDate.HasValue
            && viewModel.BankReceiptDate.Value.Date < batch.SubmissionDate.Date)
            return new ChequeOperationResult(ChequeOperationStatus.ValidationFailed,
                "The bank receipt date cannot be before the submission date.");

        string? newAttachment = null;
        try
        {
            if (viewModel.BankReceiptAttachment is not null)
            {
                if (_fileStorageService is null)
                    return new ChequeOperationResult(ChequeOperationStatus.ValidationFailed,
                        "Bank receipt storage is unavailable.");
                newAttachment = _fileStorageService.Save(
                    viewModel.BankReceiptAttachment, "cheque-bank-receipts");
            }

            var oldAttachment = batch.BankReceiptAttachment;
            batch.BankReceiptReference = viewModel.BankReceiptReference?.Trim() ?? string.Empty;
            batch.BankReceiptDate = viewModel.BankReceiptDate?.Date;
            batch.Notes = viewModel.Notes?.Trim() ?? string.Empty;
            if (newAttachment is not null)
                batch.BankReceiptAttachment = newAttachment;
            _unitOfWork.ChequeBankBatchRepository.SetOriginalVersion(batch, viewModel.Version);
            _unitOfWork.ChequeBankBatchRepository.Edit(batch);
            _unitOfWork.CommitChanges();
            if (newAttachment is not null && !string.IsNullOrWhiteSpace(oldAttachment))
                _fileStorageService!.Delete(oldAttachment);
            return new ChequeOperationResult(ChequeOperationStatus.Succeeded);
        }
        catch (FileValidationException exception)
        {
            if (newAttachment is not null) _fileStorageService?.Delete(newAttachment);
            return new ChequeOperationResult(ChequeOperationStatus.ValidationFailed, exception.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (newAttachment is not null) _fileStorageService?.Delete(newAttachment);
            return new ChequeOperationResult(ChequeOperationStatus.ConcurrencyConflict,
                "This batch was changed by another user. Reload and try again.");
        }
        catch
        {
            if (newAttachment is not null) _fileStorageService?.Delete(newAttachment);
            throw;
        }
    }

    private string? SaveProof(Microsoft.AspNetCore.Http.IFormFile? file, string category)
    {
        if (file == null) return null;
        if (_fileStorageService == null) throw new FileValidationException("File storage is unavailable.");
        return _fileStorageService.Save(file, category);
    }

    public string? GetProofAttachmentStorageKey(int id, ChequeWorkflowOperation operation)
    {
        var cheque = _unitOfWork.ChequeRepository.Get(id);
        if (cheque == null || cheque.IsDeleted) return null;
        var key = operation switch
        {
            ChequeWorkflowOperation.Withdraw => cheque.DateOfCollectAtt,
            ChequeWorkflowOperation.Return => cheque.ReturnProofAtt,
            _ => null
        };
        return string.IsNullOrWhiteSpace(key) ? null : key;
    }

    public string? GetSettlementProofAttachmentStorageKey(int settlementId)
    {
        var settlement = _unitOfWork.ChequeSettlementRepository.GetByIdWithDetails(settlementId);
        return settlement == null || string.IsNullOrWhiteSpace(settlement.ProofAttachment)
            ? null
            : settlement.ProofAttachment;
    }

    public string? GetBankReceiptAttachmentStorageKey(int id)
    {
        var batch = _unitOfWork.ChequeBankBatchRepository.GetWithDetails(id);
        return batch == null || string.IsNullOrWhiteSpace(batch.BankReceiptAttachment)
            ? null
            : batch.BankReceiptAttachment;
    }

    public byte[]? ExportBankBatchReceiptPdf(int id)
    {
        var batch = GetBankBatch(id);
        return batch == null ? null : ChequeBankBatchReceiptWriter.CreatePdf(batch);
    }

    private ChequeBankBatchDetailsViewModel MapBatch(ChequeBankBatch batch) => new()
    {
        Id = batch.Id,
        Version = batch.Version,
        BatchNumber = batch.BatchNumber,
        SubmissionDate = batch.SubmissionDate,
        BankAccountName = batch.BankAccounts.AccountName,
        SubmittedBy = batch.CreatedBy?.FullName ?? batch.CreatedBy?.UserName ?? string.Empty,
        Notes = batch.Notes,
        BankReceiptReference = batch.BankReceiptReference,
        BankReceiptDate = batch.BankReceiptDate,
        HasBankReceiptAttachment = !string.IsNullOrWhiteSpace(batch.BankReceiptAttachment),
        Cheques = batch.Cheques.OrderBy(cheque => cheque.Id).Select(cheque =>
        {
            var mapped = MapCheque(cheque);
            return new ChequeBankBatchLineViewModel(cheque.Id, cheque.ChequeNo,
                mapped.PayerName, cheque.BankName, mapped.DueDate, cheque.Amount,
                cheque.Status, cheque.ReturnReason);
        }).ToList()
    };

    public BatchClearanceViewModel? GetBatchClearance(int batchId, IReadOnlyCollection<int> chequeIds)
    {
        if (chequeIds.Count == 0 || chequeIds.Distinct().Count() != chequeIds.Count) return null;
        var batch = _unitOfWork.ChequeBankBatchRepository.GetWithDetails(batchId);
        if (batch == null || batch.IsDeleted) return null;
        var selected = batch.Cheques.Where(cheque => chequeIds.Contains(cheque.Id) && !cheque.IsDeleted).ToList();
        if (selected.Count != chequeIds.Count || selected.Any(cheque => cheque.Status != ChequeStatus.SentToBank)) return null;
        var model = new BatchClearanceViewModel { BatchId = batchId, BatchNumber = batch.BatchNumber };
        foreach (var cheque in selected)
        {
            var workflow = GetWorkflow(cheque.Id, ChequeWorkflowOperation.Withdraw, DateTime.Today)!;
            model.Cheques.Add(new BatchClearanceItem
            {
                Id = cheque.Id, Version = workflow.Version, LinkedPaymentVersion = workflow.LinkedPaymentVersion,
                BankAccountVersion = workflow.BankAccountVersion, ChequeNo = cheque.ChequeNo, Amount = cheque.Amount
            });
        }
        return model;
    }

    public ChequeOperationResult ClearBatch(BatchClearanceViewModel model)
    {
        if (model.Cheques == null || model.Cheques.Count == 0 || !model.ClearanceDate.HasValue)
            return new(ChequeOperationStatus.ValidationFailed, "Select cheques and a clearance date.");
        using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        string? proof = null;
        var committed = false;
        try
        {
            var snapshot = GetBatchClearance(model.BatchId, model.Cheques.Select(item => item.Id).ToArray());
            if (snapshot == null)
                return new(ChequeOperationStatus.InvalidTransition, "Selected cheques must belong to this batch and still be awaiting a bank result. Nothing was cleared.");
            foreach (var item in model.Cheques)
            {
                var current = snapshot.Cheques.Single(cheque => cheque.Id == item.Id);
                if (item.Version == Guid.Empty || item.Version != current.Version
                    || item.LinkedPaymentVersion != current.LinkedPaymentVersion || item.BankAccountVersion != current.BankAccountVersion)
                    return new(ChequeOperationStatus.ConcurrencyConflict, "A selected cheque or bank account changed. Reload the batch and try again. Nothing was cleared.");
            }
            foreach (var item in model.Cheques)
            {
                // Earlier clearances in this transaction advance the shared account version.
                // All submitted versions were checked against the initial snapshot above.
                var workflow = GetWorkflow(item.Id, ChequeWorkflowOperation.Withdraw, model.ClearanceDate.Value)!;
                var result = Transition(new ChequeWorkflowViewModel
                {
                    Id = item.Id, Version = item.Version, LinkedPaymentVersion = item.LinkedPaymentVersion,
                    BankAccountVersion = workflow.BankAccountVersion, OperationDate = model.ClearanceDate
                }, ChequeWorkflowOperation.Withdraw, transaction);
                if (!result.Succeeded) return result;
            }
            proof = SaveProof(model.ProofAttachment, "cheque-bank-proofs");
            if (proof != null)
                foreach (var item in model.Cheques) _unitOfWork.ChequeRepository.Get(item.Id).DateOfCollectAtt = proof;
            _unitOfWork.CommitChanges();
            transaction.Commit();
            committed = true;
            return new(ChequeOperationStatus.Succeeded);
        }
        catch (FileValidationException exception)
        {
            return new(ChequeOperationStatus.ValidationFailed, exception.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(ChequeOperationStatus.ConcurrencyConflict, "The batch changed while clearing. Nothing was cleared; reload and try again.");
        }
        catch (DbUpdateException)
        {
            return new(ChequeOperationStatus.ValidationFailed, "The selected cheques could not be cleared. Nothing was processed.");
        }
        finally
        {
            if (!committed && proof != null) _fileStorageService?.Delete(proof);
        }
    }

    private ChequeOperationResult Transition(
        ChequeWorkflowViewModel viewModel,
        ChequeWorkflowOperation operation,
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? batchTransaction = null)
    {
        string? newAttachment = null;
        var attachmentCommitted = false;
        using var ownedTransaction = batchTransaction == null ? _unitOfWork.BeginTransaction(IsolationLevel.Serializable) : null;
        var transaction = batchTransaction ?? ownedTransaction!;
        try
        {
            ChequeOperationResult Fail(ChequeOperationStatus status, string? error = null)
            {
                transaction.Rollback();
                return new ChequeOperationResult(status, error);
            }

            var cheque = _unitOfWork.ChequeRepository.Get(viewModel.Id);
            if (cheque == null || cheque.IsDeleted)
                return Fail(ChequeOperationStatus.NotFound);
            if (cheque.Status == ChequeStatus.HeldForLegal)
                return Fail(
                    ChequeOperationStatus.InvalidTransition,
                    "This cheque is held for legal proceedings and must be managed from the Legal Cases Report.");
            if (!CanTransition(cheque.Status, operation))
                return Fail(
                    ChequeOperationStatus.InvalidTransition,
                    $"Cheque {cheque.ChequeNo} is already {StatusLabel(cheque.Status)} and cannot perform this action.");
            if (!viewModel.OperationDate.HasValue)
                return Fail(ChequeOperationStatus.ValidationFailed, "Select the processing date.");
            if (operation == ChequeWorkflowOperation.SendToBank
                && (!viewModel.BankAccountId.HasValue
                    || !_bankAccountSelectionService.GetAll()
                        .Any(account => account.Id == viewModel.BankAccountId.Value)))
                return Fail(ChequeOperationStatus.ValidationFailed, "Select an active bank account.");
            if (operation != ChequeWorkflowOperation.SendToBank
                && (!cheque.BankAccountsId.HasValue
                    || !_bankAccountSelectionService.GetAll()
                        .Any(account => account.Id == cheque.BankAccountsId.Value)))
                return Fail(ChequeOperationStatus.ValidationFailed,
                    "The cheque's Project Bank Account is not active.");

            var operationDate = viewModel.OperationDate.Value.Date;
            if (operation == ChequeWorkflowOperation.SendToBank
                && operationDate < cheque.ReceivedDate.Date)
                return Fail(ChequeOperationStatus.ValidationFailed,
                    "The sent-to-bank date cannot be before the received date.");
            if (operation != ChequeWorkflowOperation.SendToBank
                && (!cheque.DateInsideAccount.HasValue
                    || operationDate < cheque.DateInsideAccount.Value.Date))
                return Fail(ChequeOperationStatus.ValidationFailed,
                    "The bank result date cannot be before the sent-to-bank date.");
            if (operation == ChequeWorkflowOperation.Withdraw && cheque.Status == ChequeStatus.Returned
                && (!cheque.ReturnedDate.HasValue || operationDate < cheque.ReturnedDate.Value.Date))
                return Fail(ChequeOperationStatus.ValidationFailed, "Clearance date cannot be before the cheque's return date.");
            var resolvedReturnReason = ResolveReturnReason(viewModel);
            if (operation == ChequeWorkflowOperation.Return
                && string.IsNullOrWhiteSpace(resolvedReturnReason))
                return Fail(ChequeOperationStatus.ValidationFailed,
                    "Enter the bank's return reason or notes.");
            if (operation == ChequeWorkflowOperation.Return && viewModel.BounceFee < 0m)
                return Fail(ChequeOperationStatus.ValidationFailed,
                    "Bounce fee cannot be negative.");
            if (operation == ChequeWorkflowOperation.Withdraw && cheque.Status == ChequeStatus.Returned
                && _unitOfWork.ChequeSettlementRepository.GetByChequeId(cheque.Id)
                    .Any(settlement => settlement.Status != ChequeSettlementStatus.Failed))
            {
                return Fail(ChequeOperationStatus.ValidationFailed,
                    "This returned cheque has settlement records; use Settle Returned Cheque instead.");
            }

            var links = _unitOfWork.ChequeRepository.GetFinancialLinks(cheque.Id);
            var sourceCount = links.Payments.Count + links.DepositCount + links.RefundCount;
            if (links.Payments.Count > 1
                || links.DepositCount > 1
                || links.RefundCount > 1
                || sourceCount > 1)
                return Fail(ChequeOperationStatus.ValidationFailed,
                    "This cheque is linked to multiple financial records and requires integrity reconciliation before processing.");

            Models.Entities.Payment? payment = links.Payments.SingleOrDefault();
            BankAccounts? settlementAccount = null;
            ChequeSettlement? pendingReplacementSettlement = null;
            Cheque? originalCheque = null;
            Models.Entities.Payment? originalPayment = null;
            decimal existingOriginalClearedTotal = 0m;
            if (operation != ChequeWorkflowOperation.SendToBank)
            {
                if (cheque.BankBatch != null
                    && cheque.BankBatch.BankAccountsId != cheque.BankAccountsId)
                    return Fail(ChequeOperationStatus.ValidationFailed,
                        "The cheque and submission batch reference different bank accounts. Reconcile the record before processing.");

                if (payment == null && operation == ChequeWorkflowOperation.Withdraw && cheque.OriginalChequeId.HasValue)
                {
                    pendingReplacementSettlement = _unitOfWork.ChequeSettlementRepository.GetByReplacementChequeId(cheque.Id);
                    if (pendingReplacementSettlement != null)
                    {
                        if (pendingReplacementSettlement.Status != ChequeSettlementStatus.Pending)
                            return Fail(ChequeOperationStatus.ConcurrencyConflict,
                                "This replacement cheque settlement is no longer pending.");

                        originalCheque = _unitOfWork.ChequeRepository.Get(pendingReplacementSettlement.ChequeId);
                        if (originalCheque == null || originalCheque.IsDeleted || originalCheque.Status != ChequeStatus.Returned)
                            return Fail(ChequeOperationStatus.ValidationFailed,
                                "The original returned cheque linked to this replacement cheque is unavailable.");

                        var originalLinks = _unitOfWork.ChequeRepository.GetFinancialLinks(originalCheque.Id);
                        originalPayment = pendingReplacementSettlement.PaymentId.HasValue
                            ? _unitOfWork.PaymentRepository.Get(pendingReplacementSettlement.PaymentId.Value)
                            : originalLinks.Payments.SingleOrDefault();
                        if (originalPayment != null)
                        {
                            if (!viewModel.LinkedPaymentVersion.HasValue)
                                return Fail(ChequeOperationStatus.ConcurrencyConflict,
                                    "Reload the cheque before settling its linked Payment.");
                            _unitOfWork.PaymentRepository.SetOriginalVersion(
                                originalPayment, viewModel.LinkedPaymentVersion.Value);
                        }

                        existingOriginalClearedTotal = _unitOfWork.ChequeSettlementRepository
                            .GetByChequeId(originalCheque.Id)
                            .Where(s => s.Id != pendingReplacementSettlement.Id
                                        && s.Status == ChequeSettlementStatus.Cleared
                                        && s.Method != ChequeSettlementMethod.Redeposit)
                            .Sum(s => s.Amount);

                        var replacementAccountId = cheque.BankBatch?.BankAccountsId ?? cheque.BankAccountsId!.Value;
                        settlementAccount = _unitOfWork.BankAccountRepository.Get(replacementAccountId);
                        if (settlementAccount == null || settlementAccount.IsDeleted)
                            return Fail(ChequeOperationStatus.ValidationFailed,
                                "The submission Bank Account is no longer available.");
                        if (!viewModel.BankAccountVersion.HasValue)
                            return Fail(ChequeOperationStatus.ConcurrencyConflict,
                                "Reload the cheque before crediting its Bank Account.");
                        _unitOfWork.BankAccountRepository.SetOriginalVersion(
                            settlementAccount, viewModel.BankAccountVersion.Value);
                    }
                }

                if (payment != null)
                {
                    if (cheque.BankBatch == null || cheque.BankBatch.IsDeleted)
                        return Fail(ChequeOperationStatus.ValidationFailed,
                            "This linked cheque has no valid submission batch and requires historical reconciliation.");
                    if (payment.TypeOfPayment != TypeOfPayment.Cheque
                        || payment.ChqeueId != cheque.Id)
                        return Fail(ChequeOperationStatus.ValidationFailed,
                            "The linked Payment does not match this cheque and cannot be settled automatically.");
                    var expectedPaymentState = cheque.Status == ChequeStatus.Returned
                        && operation == ChequeWorkflowOperation.Withdraw ? State.BouncePayment : State.PendingPayment;
                    if (payment.State != expectedPaymentState)
                        return Fail(ChequeOperationStatus.ValidationFailed,
                            "The linked Payment does not have the expected unsettled cheque state. No financial posting was made; historical reconciliation is required.");
                    if (payment.WorkflowGeneration != PaymentWorkflowGeneration.V2)
                        return Fail(ChequeOperationStatus.ValidationFailed,
                            "This legacy or unknown-workflow Payment requires historical reconciliation before automatic cheque settlement.");
                    if (payment.Amount != cheque.Amount)
                        return Fail(ChequeOperationStatus.ValidationFailed,
                            "The cheque amount does not match the linked Payment amount. Reconcile the amounts before settlement.");
                    if (operation == ChequeWorkflowOperation.Withdraw
                        && _unitOfWork.ChequeSettlementJournalRepository.ExistsForCheque(cheque.Id))
                        return Fail(ChequeOperationStatus.ConcurrencyConflict,
                            "This cheque already has a committed financial settlement. No additional posting was made.");
                    if (!viewModel.LinkedPaymentVersion.HasValue)
                        return Fail(ChequeOperationStatus.ConcurrencyConflict,
                            "Reload the cheque before processing its linked Payment.");

                    _unitOfWork.PaymentRepository.SetOriginalVersion(
                        payment, viewModel.LinkedPaymentVersion.Value);

                    if (operation == ChequeWorkflowOperation.Withdraw)
                    {
                        settlementAccount = _unitOfWork.BankAccountRepository.Get(
                            cheque.BankBatch.BankAccountsId);
                        if (settlementAccount == null || settlementAccount.IsDeleted)
                            return Fail(ChequeOperationStatus.ValidationFailed,
                                "The submission batch Bank Account is no longer available.");
                        if (!viewModel.BankAccountVersion.HasValue)
                            return Fail(ChequeOperationStatus.ConcurrencyConflict,
                                "Reload the cheque before crediting its Bank Account.");
                        _unitOfWork.BankAccountRepository.SetOriginalVersion(
                            settlementAccount, viewModel.BankAccountVersion.Value);
                    }
                }
            }

            newAttachment = SaveProof(viewModel.ProofAttachment, "cheque-bank-proofs");
            if (newAttachment != null)
            {
                if (operation == ChequeWorkflowOperation.Withdraw) cheque.DateOfCollectAtt = newAttachment;
                else if (operation == ChequeWorkflowOperation.Return) cheque.ReturnProofAtt = newAttachment;
            }
            switch (operation)
            {
                case ChequeWorkflowOperation.SendToBank:
                    // Kept for compatibility; normal submission is performed by CreateBankBatch.
                    cheque.Status = ChequeStatus.SentToBank;
                    cheque.DateInsideAccount = operationDate;
                    cheque.BankAccountsId = viewModel.BankAccountId;
                    cheque.DepositAttemptCount = Math.Max(0, cheque.DepositAttemptCount) + 1;
                    break;
                case ChequeWorkflowOperation.Withdraw:
                    cheque.Status = ChequeStatus.Withdrawn;
                    cheque.DateOfCollect = operationDate;
                    foreach (var redeposit in (cheque.Settlements ?? [])
                                 .Where(s => !s.IsDeleted
                                             && s.Method == ChequeSettlementMethod.Redeposit
                                             && s.Status == ChequeSettlementStatus.Pending))
                    {
                        redeposit.Status = ChequeSettlementStatus.Cleared;
                        redeposit.ClearedDate = operationDate;
                        _unitOfWork.ChequeSettlementRepository.Edit(redeposit);
                    }
                    if (pendingReplacementSettlement != null)
                    {
                        var balanceBefore = settlementAccount!.AccountValue;
                        settlementAccount.AccountValue += cheque.Amount;
                        _unitOfWork.BankAccountRepository.Edit(settlementAccount);

                        pendingReplacementSettlement.Status = ChequeSettlementStatus.Cleared;
                        pendingReplacementSettlement.ClearedDate = operationDate;
                        pendingReplacementSettlement.TargetBankAccountId = settlementAccount.Id;
                        pendingReplacementSettlement.Amount = cheque.Amount;
                        pendingReplacementSettlement.RequiresBankAccountTransaction = true;
                        _unitOfWork.ChequeSettlementRepository.Edit(pendingReplacementSettlement);

                        _unitOfWork.BankAccountTransactionRepository.Add(
                            new BankAccountTransaction
                            {
                                BankAccount = settlementAccount,
                                BankAccountId = settlementAccount.Id,
                                TransactionType = BankAccountTransactionType.ReplacementChequeClearance,
                                Direction = BankAccountTransactionDirection.Credit,
                                Amount = cheque.Amount,
                                BalanceBefore = balanceBefore,
                                BalanceAfter = settlementAccount.AccountValue,
                                TransactionDate = operationDate,
                                Description = $"Replacement cheque {cheque.ChequeNo} clearance for cheque #{originalCheque!.ChequeNo}",
                                PaymentId = originalPayment?.Id,
                                Cheque = cheque,
                                ChequeId = cheque.Id,
                                ChequeSettlement = pendingReplacementSettlement,
                                CreatedByUser = _currentUser.UserId!,
                                UpdatedByUser = _currentUser.UserId!
                            });

                        if (existingOriginalClearedTotal + pendingReplacementSettlement.Amount
                            >= originalCheque.Amount + originalCheque.BounceFee)
                        {
                            originalCheque.Status = ChequeStatus.Settled;
                            _unitOfWork.ChequeRepository.Edit(originalCheque);
                            if (originalPayment != null)
                            {
                                originalPayment.State = State.ClearPayment;
                                _unitOfWork.PaymentRepository.Edit(originalPayment);
                            }
                        }
                    }
                    else if (payment != null)
                    {
                        payment.State = State.ClearPayment;
                        _unitOfWork.PaymentRepository.Edit(payment);
                        settlementAccount!.AccountValue += payment.Amount;
                        _unitOfWork.BankAccountRepository.Edit(settlementAccount);
                        var settlementJournal = new ChequeSettlementJournal
                        {
                            ChequeId = cheque.Id,
                            PaymentId = payment.Id,
                            BankAccountId = settlementAccount.Id,
                            Amount = payment.Amount,
                            SettlementType = ChequeSettlementType.Clearance,
                            SettlementDate = operationDate,
                            RequiresBankAccountTransaction = true,
                            CreatedByUser = _currentUser.UserId!,
                            UpdatedByUser = _currentUser.UserId!
                        };
                        _unitOfWork.ChequeSettlementJournalRepository.Add(settlementJournal);
                        _unitOfWork.BankAccountTransactionRepository.Add(
                            new BankAccountTransaction
                            {
                                BankAccount = settlementAccount,
                                BankAccountId = settlementAccount.Id,
                                TransactionType = BankAccountTransactionType.ChequeClearance,
                                Direction = BankAccountTransactionDirection.Credit,
                                Amount = payment.Amount,
                                BalanceBefore = settlementAccount.AccountValue - payment.Amount,
                                BalanceAfter = settlementAccount.AccountValue,
                                TransactionDate = operationDate,
                                Description = $"Cheque {cheque.ChequeNo} clearance",
                                Payment = payment,
                                PaymentId = payment.Id,
                                Cheque = cheque,
                                ChequeId = cheque.Id,
                                ChequeSettlementJournal = settlementJournal,
                                CreatedByUser = _currentUser.UserId!,
                                UpdatedByUser = _currentUser.UserId!
                            });
                    }
                    break;
                case ChequeWorkflowOperation.Return:
                    cheque.Status = ChequeStatus.Returned;
                    cheque.ReturnedDate = operationDate;
                    cheque.ReturnReason = resolvedReturnReason;
                    cheque.BounceFee = viewModel.BounceFee;
                    cheque.ReturnNotes = viewModel.ReturnNotes?.Trim() ?? string.Empty;
                    foreach (var redeposit in (cheque.Settlements ?? [])
                                 .Where(s => !s.IsDeleted
                                             && s.Method == ChequeSettlementMethod.Redeposit
                                             && s.Status == ChequeSettlementStatus.Pending))
                    {
                        redeposit.Status = ChequeSettlementStatus.Failed;
                        _unitOfWork.ChequeSettlementRepository.Edit(redeposit);
                    }
                    if (cheque.OriginalChequeId.HasValue)
                    {
                        var replacementSettlement = _unitOfWork.ChequeSettlementRepository.GetByReplacementChequeId(cheque.Id);
                        if (replacementSettlement != null && replacementSettlement.Status == ChequeSettlementStatus.Pending)
                        {
                            replacementSettlement.Status = ChequeSettlementStatus.Failed;
                            _unitOfWork.ChequeSettlementRepository.Edit(replacementSettlement);
                        }
                    }
                    if (payment != null)
                    {
                        payment.State = State.BouncePayment;
                        _unitOfWork.PaymentRepository.Edit(payment);
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(operation));
            }

            _unitOfWork.ChequeRepository.SetOriginalVersion(cheque, viewModel.Version);
            _unitOfWork.ChequeRepository.Edit(cheque);
            _unitOfWork.CommitChanges();
            if (batchTransaction == null) transaction.Commit();
            attachmentCommitted = true;
            return new ChequeOperationResult(ChequeOperationStatus.Succeeded);
        }
        catch (FileValidationException exception)
        {
            transaction.Rollback();
            return new ChequeOperationResult(ChequeOperationStatus.ValidationFailed, exception.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return new ChequeOperationResult(
                ChequeOperationStatus.ConcurrencyConflict,
                "The cheque, linked Payment, or Bank Account changed. Nothing was processed; reload and try again.");
        }
        catch (DbUpdateException exception) when (IsSettlementUniquenessConflict(exception))
        {
            transaction.Rollback();
            return new ChequeOperationResult(
                ChequeOperationStatus.ConcurrencyConflict,
                "This cheque was already financially settled by another request. No additional posting was made.");
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            return new ChequeOperationResult(
                ChequeOperationStatus.ValidationFailed,
                "The bank result could not be saved. Nothing was processed.");
        }
        finally
        {
            if (!attachmentCommitted && newAttachment != null) _fileStorageService?.Delete(newAttachment);
        }
    }

    private static bool IsSettlementUniquenessConflict(DbUpdateException exception) =>
        exception.InnerException is SqliteException
        {
            SqliteErrorCode: 19,
            SqliteExtendedErrorCode: 2067
        } sqliteException
        && sqliteException.Message.Contains(
            "ChequeSettlementJournal.ChequeId", StringComparison.OrdinalIgnoreCase);

    private static bool CanTransition(ChequeStatus status, ChequeWorkflowOperation operation) =>
        status == ExpectedStatus(operation)
        || operation == ChequeWorkflowOperation.Withdraw && status == ChequeStatus.Returned;

    private static ChequeStatus ExpectedStatus(ChequeWorkflowOperation operation) => operation switch
    {
        ChequeWorkflowOperation.SendToBank => ChequeStatus.Received,
        ChequeWorkflowOperation.Withdraw or ChequeWorkflowOperation.Return => ChequeStatus.SentToBank,
        _ => throw new ArgumentOutOfRangeException(nameof(operation))
    };

    private static string ResolveReturnReason(ChequeWorkflowViewModel viewModel)
    {
        if (!string.IsNullOrWhiteSpace(viewModel.ReturnReasonCategory))
        {
            var category = viewModel.ReturnReasonCategory.Trim();
            if (string.Equals(category, ChequeReturnReasons.Other, StringComparison.OrdinalIgnoreCase))
                return viewModel.ReturnReason?.Trim() ?? string.Empty;
            return category;
        }

        return viewModel.ReturnReason?.Trim() ?? string.Empty;
    }

    private static string StatusLabel(ChequeStatus status) => status switch
    {
        ChequeStatus.SentToBank => "sent to bank",
        ChequeStatus.Withdrawn => "withdrawn",
        ChequeStatus.Returned => "returned",
        ChequeStatus.Settled => "settled",
        ChequeStatus.Cancelled => "cancelled",
        ChequeStatus.HeldForLegal => "held for legal proceedings",
        _ => "received"
    };
}
