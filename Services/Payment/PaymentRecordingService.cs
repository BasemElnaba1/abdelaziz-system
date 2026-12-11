using System.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.ViewModels.Payment;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Payment;

public sealed class PaymentRecordingService(
    IUnitOfWork unitOfWork,
    IFileStorageService fileStorageService,
    ICurrentUser currentUser,
    ILogger<PaymentRecordingService> logger,
    IPaymentFinancialCollectionEvaluator? financialCollectionEvaluator = null,
    IPropertyBankAccountResolver? propertyBankAccountResolver = null,
    IPaymentRoutingService? paymentRoutingService = null) : IPaymentRecordingService
{
    private readonly IPropertyBankAccountResolver _propertyBankAccountResolver =
        propertyBankAccountResolver ?? new PropertyBankAccountResolver(unitOfWork);
    private readonly IPaymentRoutingService _paymentRoutingService =
        paymentRoutingService ?? new PaymentRoutingService(unitOfWork);

    public PaymentOperationResult RecordSelectedCheques(BulkChequeReceiptViewModel receipt)
    {
        var selected = (receipt.Cheques ?? []).Where(cheque => cheque.Selected).ToList();
        if (selected.Count == 0)
            return PaymentOperationResult.Failure(string.Empty, "Select at least one eligible cheque.");
        if (selected.Any(cheque => cheque.PaymentId <= 0)
            || selected.GroupBy(cheque => cheque.PaymentId).Any(group => group.Count() != 1))
            return PaymentOperationResult.Failure(string.Empty,
                "Each selected cheque must appear exactly once. Nothing was received.");
        if (!receipt.ReceivedDate.HasValue)
            return PaymentOperationResult.Failure(nameof(receipt.ReceivedDate), "Select the received date.");
        if (selected.Any(cheque => cheque.PaymentVersion == Guid.Empty))
            return PaymentOperationResult.Failure(string.Empty,
                "Every selected cheque must include its current version. Reload and try again.");
        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            if (financialCollectionEvaluator == null)
            {
                transaction.Rollback();
                return PaymentOperationResult.Failure(string.Empty,
                    "Cheque eligibility validation is unavailable. Nothing was received.");
            }
            var eligibility = financialCollectionEvaluator.EvaluateManyAsync(
                    selected.Select(cheque => cheque.PaymentId).ToArray())
                .GetAwaiter().GetResult();
            if (selected.Any(cheque => !eligibility.TryGetValue(cheque.PaymentId, out var evaluation)
                                       || evaluation.Status != FinancialCollectionStatus.Outstanding))
            {
                transaction.Rollback();
                return PaymentOperationResult.Failure(string.Empty,
                    "One or more selected cheques are no longer eligible to be received. Nothing was received.");
            }

            var contractId = 0;
            var validated = new List<(ViewPaymentViewModel Submitted,
                Models.Entities.Payment Scheduled, BankAccounts PostingAccount)>();
            foreach (var entry in selected)
            {
                var scheduled = unitOfWork.PaymentRepository.GetPaymnetIncludeAll(entry.PaymentId);
                var submitted = new ViewPaymentViewModel
                {
                    Id = entry.PaymentId,
                    Version = entry.PaymentVersion,
                    TypeOfPayment = TypeOfPayment.Cheque,
                    Cash = null,
                    Transfer = null,
                    Chqeue = new HossamFullAuth.ViewModels.Cheque.ViewChequeViewModel
                    {
                        Amount = scheduled?.Amount ?? 0,
                        ReceivedDate = receipt.ReceivedDate.Value.Date,
                        BankName = (entry.BankName ?? string.Empty).Trim(),
                        ChequeNo = (entry.ChequeNo ?? string.Empty).Trim()
                    }
                };
                var validation = Validate(submitted, scheduled);
                if (validation != null)
                {
                    transaction.Rollback();
                    return PaymentOperationResult.Failure(string.Empty,
                        $"Cheque for Payment #{entry.PaymentId:D5} was not received. " +
                        (validation.Errors.FirstOrDefault()?.Message ?? "It is no longer eligible."));
                }

                var route = _paymentRoutingService.ResolveForPayment(scheduled!, TypeOfPayment.Cheque);
                if (!route.Succeeded || route.Account == null)
                {
                    transaction.Rollback();
                    return PaymentOperationResult.Failure(
                        string.Empty,
                        route.Error ?? IPropertyBankAccountResolver.MissingAccountMessage);
                }

                validated.Add((submitted, scheduled!, route.Account));
            }

            // Validate every selected row before mutating any tracked financial entity.
            // This keeps the bulk operation all-or-nothing even when a later row is stale.
            foreach (var item in validated)
            {
                unitOfWork.PaymentRepository.SetOriginalVersion(item.Scheduled, item.Submitted.Version);
                ApplyPayment(item.Submitted, item.Scheduled, item.PostingAccount, []);
                contractId = item.Scheduled.ContractId;
            }

            unitOfWork.CommitChanges();
            transaction.Commit();
            return PaymentOperationResult.Success(contractId);
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return PaymentOperationResult.Failure(string.Empty,
                "One or more selected cheques changed during receipt. Nothing was received; reload and try again.");
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            return PaymentOperationResult.Failure(string.Empty,
                "The selected cheques could not be received. Nothing was received.");
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            logger.LogError(exception,
                "Bulk cheque receipt rolled back for payments {PaymentIds} by user {UserId}",
                selected.Select(cheque => cheque.PaymentId).ToArray(), currentUser.UserId);
            throw;
        }
    }

    public PaymentOperationResult QueueContractChequeReceipt(Models.Entities.Payment payment, DateTime receivedDate)
    {
        var submitted = new ViewPaymentViewModel
        {
            Id = payment.Id, Version = payment.Version, TypeOfPayment = TypeOfPayment.Cheque,
            Cash = null, Transfer = null,
            Chqeue = new ViewModels.Cheque.ViewChequeViewModel
            {
                Amount = payment.Amount, ReceivedDate = receivedDate.Date,
                BankName = payment.ScheduledChequeBankName, ChequeNo = payment.ScheduledChequeNumber
            }
        };
        var validation = Validate(submitted, payment);
        if (validation != null) return validation;
        var postingValidation = ResolveRequiredPostingAccount(payment, payment.TypeOfPayment, out var postingAccount);
        if (postingValidation != null) return postingValidation;
        ApplyPayment(submitted, payment, postingAccount, []);
        return PaymentOperationResult.Success(payment.ContractId);
    }

    public PaymentOperationResult Record(ViewPaymentViewModel payment)
    {
        var savedFiles = new List<string>();
        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var scheduled = unitOfWork.PaymentRepository.GetPaymnetIncludeAll(payment.Id);
            var validation = Validate(payment, scheduled);
            if (validation != null)
            {
                transaction.Rollback();
                return validation;
            }

            var postingValidation = ResolveRequiredPostingAccount(scheduled!, payment.TypeOfPayment, out var postingAccount);
            if (postingValidation != null)
            {
                transaction.Rollback();
                return postingValidation;
            }

            unitOfWork.PaymentRepository.SetOriginalVersion(scheduled!, payment.Version);
            ApplyPayment(payment, scheduled!, postingAccount, savedFiles);
            unitOfWork.CommitChanges();
            transaction.Commit();
            return PaymentOperationResult.Success(scheduled!.ContractId);
        }
        catch (FileValidationException exception)
        {
            transaction.Rollback();
            Cleanup(savedFiles);
            return PaymentOperationResult.Failure(string.Empty, exception.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            Cleanup(savedFiles);
            return PaymentOperationResult.Failure(string.Empty,
                "The payment or its Bank Account was changed by another user. " +
                "Reload the latest data and try again.");
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            Cleanup(savedFiles);
            logger.LogError(exception,
                "Payment operation rolled back for scheduled payment {PaymentId} by user {UserId}",
                payment.Id, currentUser.UserId);
            throw;
        }
    }

    public async Task<CashTransferResult> TransferCashToBankAsync(
        IReadOnlyCollection<int> paymentIds,
        CancellationToken cancellationToken = default)
    {
        var ids = (paymentIds ?? []).Where(id => id > 0).Distinct().ToArray();
        if (ids.Length == 0 || (paymentIds != null && paymentIds.Any(id => id <= 0)))
            return CashTransferResult.Failure("Select at least one eligible un-deposited cash payment.");

        if (financialCollectionEvaluator == null)
            return CashTransferResult.Failure("Cash collection eligibility validation is unavailable. Nothing was transferred.");

        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var evaluations = await financialCollectionEvaluator.EvaluateManyAsync(ids, cancellationToken);
            var validated = new List<(Models.Entities.Payment Payment, Cash Cash)>();

            foreach (var id in ids)
            {
                var payment = unitOfWork.PaymentRepository.GetPaymnetIncludeAll(id);
                if (payment == null
                    || payment.IsDeleted
                    || payment.TypeOfPayment != TypeOfPayment.Cash
                    || !evaluations.TryGetValue(id, out var evaluation)
                    || evaluation.Status != FinancialCollectionStatus.Collected
                    || payment.Cash == null
                    || payment.Cash.IsDeleted
                    || payment.Cash.DateInsideAccount.HasValue)
                {
                    transaction.Rollback();
                    return CashTransferResult.Failure(
                        $"Payment #{id:D5} is not an eligible un-deposited collected cash payment. Nothing was transferred.");
                }

                validated.Add((payment, payment.Cash));
            }

            var transferredAt = DateTime.UtcNow;
            var userId = currentUser.UserId;
            decimal totalAmount = 0m;

            foreach (var item in validated)
            {
                item.Cash.DateInsideAccount = transferredAt;
                item.Cash.UpdatedDate = transferredAt;
                if (!string.IsNullOrWhiteSpace(userId))
                    item.Cash.UpdatedByUser = userId;
                unitOfWork.CashRepository.Edit(item.Cash);
                totalAmount += item.Payment.Amount;
            }

            unitOfWork.CommitChanges();
            transaction.Commit();
            return CashTransferResult.Success(validated.Count, totalAmount, transferredAt);
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return CashTransferResult.Failure(
                "One or more selected cash payments changed during transfer. Reload and try again.");
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            return CashTransferResult.Failure("The selected cash payments could not be transferred. Nothing was changed.");
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            logger.LogError(exception,
                "Bulk cash-to-bank transfer rolled back for payments {PaymentIds} by user {UserId}",
                ids, currentUser.UserId);
            throw;
        }
    }

    private PaymentOperationResult? Validate(
        ViewPaymentViewModel submitted,
        Models.Entities.Payment? scheduled)
    {
        if (scheduled == null)
            return PaymentOperationResult.Failure(string.Empty,
                "This scheduled payment no longer exists.");

        var installmentPaidAmount = unitOfWork.Context.Set<ScheduledInstallment>()
            .AsNoTracking()
            .Where(i => !i.IsDeleted && i.LegacyPaymentId == scheduled.Id)
            .Select(i => (decimal?)i.PaidAmount)
            .FirstOrDefault();

        var hasClearedChequeSettlements = scheduled.ChqeueId.HasValue
            && unitOfWork.Context.Set<ChequeSettlement>()
                .AsNoTracking()
                .Any(s => !s.IsDeleted
                    && s.ChequeId == scheduled.ChqeueId.Value
                    && s.Status == ChequeSettlementStatus.Cleared
                    && s.Method != ChequeSettlementMethod.Redeposit);

        var mutability = PaymentMethodMutabilityGuard.Evaluate(
            scheduled,
            collectionStatus: null,
            installmentPaidAmount: installmentPaidAmount,
            hasClearedChequeSettlements: hasClearedChequeSettlements);

        if (!mutability.CanSwitchMethod)
        {
            if (!submitted.AllowMethodChange
                && scheduled.State != State.PendingPayment
                && scheduled.State != State.ClearPayment)
            {
                return PaymentOperationResult.Failure(string.Empty,
                    "Only an unrecorded pending payment can be recorded.");
            }

            return PaymentOperationResult.Failure(string.Empty,
                mutability.Reason ?? "Only an unrecorded pending payment can be recorded.");
        }

        var isSwitchingCheque = submitted.AllowMethodChange
            && mutability.RequiresChequeCancellation
            && (submitted.TypeOfPayment != TypeOfPayment.Cheque || scheduled.Chqeue?.Status == ChequeStatus.Returned);

        if (HasMethodRecord(scheduled) && !isSwitchingCheque)
            return PaymentOperationResult.Failure(string.Empty,
                "This payment already has payment method details and cannot be recorded again.");

        if (submitted.TypeOfPayment != scheduled.TypeOfPayment && !submitted.AllowMethodChange)
            return PaymentOperationResult.Failure(nameof(submitted.TypeOfPayment),
                "The recorded payment method must match the scheduled payment method.");

        var hasOnlySelectedDetails = submitted.TypeOfPayment switch
        {
            TypeOfPayment.Cash => submitted.Cash != null
                                  && submitted.Transfer == null
                                  && submitted.Chqeue == null,
            TypeOfPayment.BankTransfer => submitted.Transfer != null
                                          && submitted.Cash == null
                                          && submitted.Chqeue == null,
            TypeOfPayment.Cheque => submitted.Chqeue != null
                                    && submitted.Cash == null
                                    && submitted.Transfer == null,
            _ => false
        };
        if (!hasOnlySelectedDetails)
            return PaymentOperationResult.Failure(nameof(submitted.TypeOfPayment),
                "Enter details only for the scheduled payment method.");

        var receivedAmount = submitted.TypeOfPayment switch
        {
            TypeOfPayment.Cheque => submitted.Chqeue!.Amount,
            TypeOfPayment.BankTransfer => submitted.Transfer!.Amount,
            TypeOfPayment.Cash => submitted.Cash!.Amount,
            _ => 0
        };
        if (receivedAmount != scheduled.Amount)
            return PaymentOperationResult.Failure(nameof(submitted.Amount),
                "The received amount must exactly match the scheduled payment amount.");

        return null;
    }

    private static bool HasMethodRecord(Models.Entities.Payment payment) =>
        payment.CashId.HasValue
        || payment.TransferId.HasValue
        || payment.ChqeueId.HasValue
        || payment.Cash != null
        || payment.Transfer != null
        || payment.Chqeue != null;

    private void ApplyPayment(
        ViewPaymentViewModel submitted,
        Models.Entities.Payment current,
        BankAccounts? postingAccount,
        ICollection<string> savedFiles)
    {
        var userId = currentUser.UserId ?? string.Empty;
        var notes = (submitted.Notes ?? string.Empty).Trim();

        var isReplacingExistingCheque = submitted.AllowMethodChange
            && current.Chqeue != null
            && !current.Chqeue.IsDeleted
            && (current.Chqeue.Status == ChequeStatus.Received && !current.Chqeue.ChequeBankBatchId.HasValue
                || current.Chqeue.Status == ChequeStatus.Returned);

        if (submitted.AllowMethodChange
            && (submitted.TypeOfPayment != current.TypeOfPayment || isReplacingExistingCheque))
        {
            var originalMethod = current.TypeOfPayment;
            var chequeNo = !string.IsNullOrWhiteSpace(current.Chqeue?.ChequeNo)
                ? current.Chqeue.ChequeNo.Trim()
                : (current.ScheduledChequeNumber ?? string.Empty).Trim();
            var bankName = !string.IsNullOrWhiteSpace(current.Chqeue?.BankName)
                ? current.Chqeue.BankName.Trim()
                : (current.ScheduledChequeBankName ?? string.Empty).Trim();

            var originalLabel = ViewModels.UI.FinancialUiPresentation.PaymentMethod(originalMethod);
            var newLabel = ViewModels.UI.FinancialUiPresentation.PaymentMethod(submitted.TypeOfPayment);

            if (isReplacingExistingCheque && current.Chqeue != null)
            {
                var previousStatus = current.Chqeue.Status;
                current.Chqeue.Status = ChequeStatus.Cancelled;
                current.Chqeue.ReturnedDate ??= DateTime.Today;
                if (string.IsNullOrWhiteSpace(current.Chqeue.ReturnReason))
                {
                    current.Chqeue.ReturnReason = $"Cheque cancelled & returned to tenant (switched to {newLabel})";
                }
                var cancelAudit = $"[Replaced by {newLabel} on {DateTime.Today:dd MMM yyyy}; previous status: {previousStatus}]";
                current.Chqeue.ReturnNotes = string.IsNullOrWhiteSpace(current.Chqeue.ReturnNotes)
                    ? cancelAudit
                    : $"{current.Chqeue.ReturnNotes}\n{cancelAudit}";
                current.Chqeue.UpdatedByUser = userId;
                current.Chqeue.UpdatedDate = DateTime.Now;
                unitOfWork.ChequeRepository.Edit(current.Chqeue);
                current.ChqeueId = null;
                current.Chqeue = null!;
            }

            if (submitted.TypeOfPayment != TypeOfPayment.Cheque)
            {
                current.ScheduledChequeBankName = string.Empty;
                current.ScheduledChequeNumber = string.Empty;
            }

            current.TypeOfPayment = submitted.TypeOfPayment;

            string auditNote;
            if (originalMethod == TypeOfPayment.Cheque)
            {
                var chequeRef = !string.IsNullOrWhiteSpace(chequeNo)
                    ? $"Cheque #{chequeNo}" + (!string.IsNullOrWhiteSpace(bankName) ? $" ({bankName})" : string.Empty)
                    : "Scheduled cheque";
                auditNote = $"[Payment method changed from {originalLabel} to {newLabel} on {DateTime.Today:dd MMM yyyy} — {chequeRef} cancelled and returned to tenant]";
            }
            else
            {
                auditNote = $"[Payment method changed from {originalLabel} to {newLabel} on {DateTime.Today:dd MMM yyyy}]";
            }

            notes = string.IsNullOrWhiteSpace(notes) ? auditNote : $"{notes}\n{auditNote}";
        }

        current.Notes = notes;
        switch (current.TypeOfPayment)
        {
            case TypeOfPayment.Cash:
                var cashInput = submitted.Cash!;
                var cash = cashInput.CashViewModelToModel();
                cash.Id = 0;
                cash.BankStateAtt = SaveOptional(cashInput.BankStateAtt, string.Empty, savedFiles);
                cash.DepositRecAtt = SaveOptional(cashInput.DepositRecAtt, string.Empty, savedFiles);
                cash.CreatedByUser = userId;
                cash.UpdatedByUser = userId;
                unitOfWork.CashRepository.Add(cash);
                current.Cash = cash;
                current.State = State.ClearPayment;
                if (postingAccount != null)
                    current.TargetAccountId = postingAccount.Id;
                PostRentPayment(current, postingAccount, cash, null);
                break;

            case TypeOfPayment.BankTransfer:
                var transferInput = submitted.Transfer!;
                var transferRef = !string.IsNullOrWhiteSpace(transferInput.ReferenceNumber)
                    ? transferInput.ReferenceNumber.Trim()
                    : (current.ScheduledTransferReference ?? string.Empty).Trim();
                var transfer = new Transfer
                {
                    ReferenceNumber = transferRef,
                    TransferApprovalAtt = SaveOptional(
                        transferInput.TransferApprovalAttachment, string.Empty, savedFiles),
                    BankStateAtt = SaveOptional(
                        transferInput.BankStateAttachment, string.Empty, savedFiles),
                    DateOfCollect = transferInput.DateOfCollect,
                    Amount = transferInput.Amount,
                    CreatedByUser = userId,
                    UpdatedByUser = userId
                };
                unitOfWork.BankTransferRepository.Add(transfer);
                current.Transfer = transfer;
                current.State = State.ClearPayment;
                if (postingAccount != null)
                    current.TargetAccountId = postingAccount.Id;
                PostRentPayment(current, postingAccount, null, transfer);
                break;

            case TypeOfPayment.Cheque:
                var chequeInput = submitted.Chqeue!;
                var cheque = new Cheque
                {
                    ChequeNo = chequeInput.ChequeNo ?? string.Empty,
                    BankName = chequeInput.BankName ?? string.Empty,
                    CopyAtt = SaveOptional(chequeInput.CopyAttachment, string.Empty, savedFiles),
                    BankStateAtt = SaveOptional(chequeInput.BankStateAttachment, string.Empty, savedFiles),
                    DateOfCollectAtt = SaveOptional(
                        chequeInput.DateOfCollectAttachment, string.Empty, savedFiles),
                    ReceivedDate = chequeInput.ReceivedDate,
                    Amount = chequeInput.Amount,
                    Status = ChequeStatus.Received,
                    BankAccountsId = postingAccount!.Id,
                    DateInsideAccount = null,
                    DateOfCollect = null,
                    ReturnedDate = null,
                    ReturnReason = string.Empty,
                    CreatedByUser = userId,
                    UpdatedByUser = userId
                };
                unitOfWork.ChequeRepository.Add(cheque);
                current.Chqeue = cheque;
                current.TargetAccountId = postingAccount.Id;
                current.State = State.PendingPayment;
                break;

            default:
                throw new InvalidOperationException("The scheduled payment method is invalid.");
        }

        current.UpdatedByUser = userId;
        current.UpdatedDate = DateTime.Now;
        unitOfWork.PaymentRepository.Edit(current);
    }

    private PaymentOperationResult? ResolveRequiredPostingAccount(
        Models.Entities.Payment payment,
        TypeOfPayment targetMethod,
        out BankAccounts? postingAccount)
    {
        postingAccount = null;
        if (payment.Type != PaymentType.RentPayment
            && targetMethod != TypeOfPayment.Cheque)
            return null;

        var route = _paymentRoutingService.ResolveForPayment(payment, targetMethod);
        if (!route.Succeeded || route.Account == null)
        {
            return PaymentOperationResult.Failure(
                string.Empty,
                route.Error ?? IPropertyBankAccountResolver.MissingAccountMessage);
        }

        postingAccount = route.Account;
        return null;
    }

    private void PostRentPayment(
        Models.Entities.Payment payment,
        BankAccounts? postingAccount,
        Cash? cash,
        Transfer? transfer)
    {
        // VAT/non-rent rows use their existing collection-evidence workflow and are
        // intentionally not posted to the Project's rent-income account.
        if (payment.Type != PaymentType.RentPayment) return;
        if (postingAccount == null)
            throw new InvalidOperationException("The required Project Bank Account was not validated.");

        var balanceBefore = postingAccount.AccountValue;
        postingAccount.AccountValue += payment.Amount;
        if (cash != null) cash.RequiresBankAccountTransaction = true;
        if (transfer != null) transfer.RequiresBankAccountTransaction = true;
        unitOfWork.BankAccountRepository.Edit(postingAccount);
        unitOfWork.BankAccountTransactionRepository.Add(
            new BankAccountTransaction
            {
                BankAccount = postingAccount,
                BankAccountId = postingAccount.Id,
                TransactionType = cash != null
                    ? BankAccountTransactionType.CashPaymentReceipt
                    : BankAccountTransactionType.TransferPaymentReceipt,
                Direction = BankAccountTransactionDirection.Credit,
                Amount = payment.Amount,
                BalanceBefore = balanceBefore,
                BalanceAfter = postingAccount.AccountValue,
                TransactionDate = cash?.ReceivedDate
                                  ?? transfer?.DateOfCollect
                                  ?? DateTime.UtcNow,
                Description = $"Rent collection for Payment #{payment.Id}",
                Payment = payment,
                PaymentId = payment.Id,
                Cash = cash,
                Transfer = transfer,
                CreatedByUser = currentUser.UserId!,
                UpdatedByUser = currentUser.UserId!
            });
    }

    private string SaveOptional(IFormFile? file, string? existingKey, ICollection<string> savedFiles)
    {
        if (file == null) return existingKey ?? string.Empty;
        var key = fileStorageService.Save(file, "payments");
        savedFiles.Add(key);
        return key;
    }

    private void Cleanup(IEnumerable<string> keys)
    {
        foreach (var key in keys) fileStorageService.Delete(key);
    }
}
