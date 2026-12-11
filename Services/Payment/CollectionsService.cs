using System.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Payment;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Payment;

public sealed class CollectionsService(IUnitOfWork unitOfWork) : ICollectionsService
{
    public async Task<CollectionsIndexViewModel> GetInstallmentsIndexAsync(
        int? projectId = null,
        ScheduledInstallmentStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = unitOfWork.Context.Set<ScheduledInstallment>()
            .AsNoTracking()
            .Include(i => i.Contract).ThenInclude(c => c.Tenant)
            .Include(i => i.Contract).ThenInclude(c => c.Unit).ThenInclude(u => u.Project)
            .Include(i => i.Transactions)
            .Where(i => !i.IsDeleted && !i.Contract.IsDeleted);

        if (projectId.HasValue)
            query = query.Where(i => i.Contract.Unit.ProjectId == projectId.Value);

        if (status.HasValue)
            query = query.Where(i => i.Status == status.Value);
        else
            query = query.Where(i => i.Status == ScheduledInstallmentStatus.Due
                                     || i.Status == ScheduledInstallmentStatus.PartiallyPaid
                                     || i.Status == ScheduledInstallmentStatus.Paid);

        var items = await query
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.InstallmentNumber)
            .ToListAsync(cancellationToken);

        var properties = await unitOfWork.Context.Set<Models.Entities.Project>()
            .AsNoTracking()
            .Where(p => !p.IsDeleted)
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        return new CollectionsIndexViewModel
        {
            FilterProjectId = projectId,
            FilterStatus = status,
            Properties = properties,
            Installments = items.Select(MapSummary).ToList()
        };
    }

    public async Task<IReadOnlyList<ScheduledInstallmentSummaryViewModel>> GetContractInstallmentsAsync(
        int contractId,
        CancellationToken cancellationToken = default)
    {
        var items = await unitOfWork.Context.Set<ScheduledInstallment>()
            .AsNoTracking()
            .Include(i => i.Contract).ThenInclude(c => c.Tenant)
            .Include(i => i.Contract).ThenInclude(c => c.Unit).ThenInclude(u => u.Project)
            .Include(i => i.Transactions)
            .Where(i => !i.IsDeleted && i.ContractId == contractId)
            .OrderBy(i => i.InstallmentNumber)
            .ThenBy(i => i.DueDate)
            .ToListAsync(cancellationToken);

        return items.Select(MapSummary).ToList();
    }

    public async Task<InstallmentDetailsViewModel?> GetInstallmentDetailsAsync(
        int installmentId,
        CancellationToken cancellationToken = default)
    {
        var installment = await unitOfWork.Context.Set<ScheduledInstallment>()
            .AsNoTracking()
            .Include(i => i.Contract).ThenInclude(c => c.Tenant)
            .Include(i => i.Contract).ThenInclude(c => c.Unit).ThenInclude(u => u.Project)
            .Include(i => i.Transactions).ThenInclude(t => t.PropertyBankAccount)
            .Include(i => i.Transactions).ThenInclude(t => t.Cheque)
            .FirstOrDefaultAsync(i => !i.IsDeleted && i.Id == installmentId, cancellationToken);

        if (installment == null)
            return null;

        var projectId = installment.Contract.Unit.ProjectId;
        var allActiveAccounts = await unitOfWork.Context.Set<PropertyBankAccount>()
            .AsNoTracking()
            .Include(a => a.BankAccount)
            .Where(a => !a.IsDeleted && a.ProjectId == projectId && a.IsActive)
            .OrderByDescending(a => a.IsDefault)
            .ThenBy(a => a.Id)
            .ToListAsync(cancellationToken);

        var bankAccounts = allActiveAccounts
            .Where(a => a.AccountType == PropertyAccountType.Bank)
            .ToList();
        var cashAccounts = allActiveAccounts
            .Where(a => a.AccountType == PropertyAccountType.Cash)
            .ToList();

        var transactions = installment.Transactions
            .Where(t => !t.IsDeleted)
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.Id)
            .ToList();

        var defaultBankAccountId = bankAccounts.FirstOrDefault(a => a.IsDefault)?.Id ?? bankAccounts.FirstOrDefault()?.Id;

        return new InstallmentDetailsViewModel
        {
            Installment = installment,
            ProjectId = projectId,
            PropertyName = installment.Contract.Unit.Project.Name,
            UnitName = installment.Contract.Unit.Name,
            TenantName = $"{installment.Contract.Tenant.FirstName} {installment.Contract.Tenant.LastName}".Trim(),
            ContractReference = string.IsNullOrWhiteSpace(installment.Contract.TawtheeqNo)
                ? $"Contract #{installment.ContractId}"
                : installment.Contract.TawtheeqNo,
            PropertyBankAccounts = bankAccounts,
            PropertyCashAccounts = cashAccounts,
            Transactions = transactions,
            RecordInput = new RecordInstallmentTransactionInput
            {
                ScheduledInstallmentId = installment.Id,
                Amount = installment.RemainingBalance,
                TransactionDate = DateTime.Today,
                PropertyBankAccountId = defaultBankAccountId,
                ChequeDueDate = installment.DueDate
            },
            ReplaceInput = new ReplaceChequeTransactionInput
            {
                ScheduledInstallmentId = installment.Id,
                Amount = installment.RemainingBalance,
                PaymentDate = DateTime.Today,
                ReturnDate = DateTime.Today,
                PropertyBankAccountId = defaultBankAccountId
            }
        };
    }

    public async Task<CollectionsOperationResult> RecordTransactionAsync(
        RecordInstallmentTransactionInput input,
        CancellationToken cancellationToken = default)
    {
        if (input.Amount <= 0m)
            return CollectionsOperationResult.Failure("Transaction amount must be greater than zero.");

        using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var installment = await unitOfWork.Context.Set<ScheduledInstallment>()
                .Include(i => i.Contract).ThenInclude(c => c.Unit)
                .Include(i => i.Transactions)
                .FirstOrDefaultAsync(i => !i.IsDeleted && i.Id == input.ScheduledInstallmentId, cancellationToken);

            if (installment == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return CollectionsOperationResult.Failure("Scheduled installment not found.");
            }
            if (installment.Status is ScheduledInstallmentStatus.FrozenLegal or ScheduledInstallmentStatus.BadDebt or ScheduledInstallmentStatus.Voided)
            {
                await transaction.RollbackAsync(cancellationToken);
                return CollectionsOperationResult.Failure($"Installment #{installment.InstallmentNumber} is {installment.Status} and cannot accept regular collection payments.");
            }

            RecalculateInstallment(installment);
            if (input.Amount > installment.RemainingBalance)
            {
                await transaction.RollbackAsync(cancellationToken);
                return CollectionsOperationResult.Failure(
                    $"Amount AED {input.Amount:N2} exceeds remaining balance AED {installment.RemainingBalance:N2}.");
            }

            var projectId = installment.Contract.Unit.ProjectId;
            PropertyBankAccount? targetPropertyAccount;

            if (input.Method == TypeOfPayment.Cash)
            {
                var (cashAccount, cashError) = await ResolvePropertyAccountAsync(
                    projectId, PropertyAccountType.Cash, input.PropertyBankAccountId, cancellationToken);
                if (cashError != null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return CollectionsOperationResult.Failure(cashError);
                }
                targetPropertyAccount = cashAccount;
            }
            else if (input.Method == TypeOfPayment.BankTransfer)
            {
                if (string.IsNullOrWhiteSpace(input.ReferenceNumber))
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return CollectionsOperationResult.Failure("Bank transfer reference number is required.");
                }

                var (bankAccount, bankError) = await ResolvePropertyAccountAsync(
                    projectId, PropertyAccountType.Bank, input.PropertyBankAccountId, cancellationToken);
                if (bankError != null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return CollectionsOperationResult.Failure(bankError);
                }
                targetPropertyAccount = bankAccount;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(input.ChequeNumber))
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return CollectionsOperationResult.Failure("Cheque number is required.");
                }
                if (string.IsNullOrWhiteSpace(input.ChequeBankName))
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return CollectionsOperationResult.Failure("Cheque issuing bank name is required.");
                }

                var (bankAccount, bankError) = await ResolvePropertyAccountAsync(
                    projectId, PropertyAccountType.Bank, input.PropertyBankAccountId, cancellationToken);
                if (bankError != null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return CollectionsOperationResult.Failure(bankError);
                }
                targetPropertyAccount = bankAccount;
            }

            Cheque? cheque = null;
            if (input.Method == TypeOfPayment.Cheque)
            {
                cheque = new Cheque
                {
                    BankName = input.ChequeBankName.Trim(),
                    ChequeNo = input.ChequeNumber.Trim(),
                    ReceivedDate = input.TransactionDate,
                    Amount = input.Amount,
                    CopyAtt = string.Empty,
                    DateOfCollectAtt = string.Empty,
                    BankStateAtt = string.Empty,
                    Status = ChequeStatus.Received,
                    BankAccountsId = targetPropertyAccount?.BankAccountId
                };
                unitOfWork.ChequeRepository.Add(cheque);
                unitOfWork.CommitChanges();
            }

            var isImmediateClear = input.Method is TypeOfPayment.Cash or TypeOfPayment.BankTransfer;
            var receiptNumber = isImmediateClear
                ? (string.IsNullOrWhiteSpace(input.ReceiptNumber)
                    ? GenerateReceiptNumber(installment.Id)
                    : input.ReceiptNumber.Trim())
                : string.Empty;

            var tx = new PaymentTransaction
            {
                ScheduledInstallmentId = installment.Id,
                Method = input.Method,
                Status = isImmediateClear ? PaymentTransactionStatus.Cleared : PaymentTransactionStatus.Pending,
                Amount = input.Amount,
                TransactionDate = input.TransactionDate,
                ReceiptNumber = receiptNumber,
                ReferenceNumber = input.ReferenceNumber?.Trim() ?? string.Empty,
                PropertyBankAccountId = targetPropertyAccount?.Id,
                ChequeId = cheque?.Id,
                ChequeNumber = input.ChequeNumber?.Trim() ?? string.Empty,
                ChequeBankName = input.ChequeBankName?.Trim() ?? string.Empty,
                ChequeDueDate = input.Method == TypeOfPayment.Cheque ? (input.ChequeDueDate ?? installment.DueDate) : null,
                RequiresBankAccountTransaction = isImmediateClear && targetPropertyAccount != null,
                Notes = input.Notes?.Trim() ?? string.Empty
            };

            unitOfWork.Context.Set<PaymentTransaction>().Add(tx);
            unitOfWork.CommitChanges();

            if (tx.RequiresBankAccountTransaction && targetPropertyAccount != null)
            {
                var desc = input.Method == TypeOfPayment.Cash
                    ? $"Installment #{installment.InstallmentNumber} Cash Collection ({tx.ReceiptNumber})"
                    : $"Installment #{installment.InstallmentNumber} Bank Transfer ({tx.ReferenceNumber})";
                PostCreditToPropertyBankAccount(targetPropertyAccount.BankAccount, tx, desc);
            }

            RecalculateInstallment(installment);
            await SyncLegacyPaymentIfPaidAsync(installment, tx, cancellationToken);

            unitOfWork.CommitChanges();
            await transaction.CommitAsync(cancellationToken);
            return CollectionsOperationResult.Success(tx.Id, tx.ReceiptNumber);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            return CollectionsOperationResult.Failure(ex.InnerException?.Message ?? ex.Message);
        }
    }

    public async Task<CollectionsOperationResult> ClearChequeTransactionAsync(
        int transactionId,
        int propertyBankAccountId,
        DateTime clearedDate,
        CancellationToken cancellationToken = default)
    {
        using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var tx = await unitOfWork.Context.Set<PaymentTransaction>()
                .Include(t => t.ScheduledInstallment).ThenInclude(i => i.Contract).ThenInclude(c => c.Unit)
                .Include(t => t.ScheduledInstallment).ThenInclude(i => i.Transactions)
                .Include(t => t.Cheque)
                .FirstOrDefaultAsync(t => !t.IsDeleted && t.Id == transactionId, cancellationToken);

            if (tx == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return CollectionsOperationResult.Failure("Cheque transaction not found.");
            }
            if (tx.Method != TypeOfPayment.Cheque || tx.Status is not (PaymentTransactionStatus.Pending or PaymentTransactionStatus.Deposited))
            {
                await transaction.RollbackAsync(cancellationToken);
                return CollectionsOperationResult.Failure("Only pending or deposited cheque transactions can be cleared.");
            }

            var installment = tx.ScheduledInstallment;
            if (installment.Status is ScheduledInstallmentStatus.FrozenLegal or ScheduledInstallmentStatus.BadDebt or ScheduledInstallmentStatus.Voided)
            {
                await transaction.RollbackAsync(cancellationToken);
                return CollectionsOperationResult.Failure($"Installment #{installment.InstallmentNumber} is {installment.Status} and cannot be cleared here.");
            }
            RecalculateInstallment(installment);
            if (tx.Amount > installment.RemainingBalance)
            {
                await transaction.RollbackAsync(cancellationToken);
                return CollectionsOperationResult.Failure(
                    $"Clearing AED {tx.Amount:N2} would exceed remaining balance AED {installment.RemainingBalance:N2}.");
            }

            var projectId = installment.Contract.Unit.ProjectId;
            var requestedId = propertyBankAccountId > 0 ? propertyBankAccountId : tx.PropertyBankAccountId;
            var (targetAccount, bankError) = await ResolvePropertyAccountAsync(
                projectId, PropertyAccountType.Bank, requestedId, cancellationToken);
            if (bankError != null || targetAccount == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return CollectionsOperationResult.Failure(bankError ?? "Selected Property Bank Account is invalid or inactive.");
            }

            tx.Status = PaymentTransactionStatus.Cleared;
            tx.PropertyBankAccountId = targetAccount.Id;
            tx.TransactionDate = clearedDate;
            tx.RequiresBankAccountTransaction = true;
            if (string.IsNullOrWhiteSpace(tx.ReceiptNumber))
                tx.ReceiptNumber = GenerateReceiptNumber(installment.Id);

            if (tx.Cheque != null)
            {
                tx.Cheque.Status = ChequeStatus.Withdrawn;
                tx.Cheque.DateInsideAccount ??= clearedDate;
                tx.Cheque.DateOfCollect = clearedDate;
                tx.Cheque.BankAccountsId = targetAccount.BankAccountId;
            }

            PostCreditToPropertyBankAccount(
                targetAccount.BankAccount,
                tx,
                $"Installment #{installment.InstallmentNumber} Cheque #{tx.ChequeNumber} Cleared");

            RecalculateInstallment(installment);
            await SyncLegacyPaymentIfPaidAsync(installment, tx, cancellationToken);

            unitOfWork.CommitChanges();
            await transaction.CommitAsync(cancellationToken);
            return CollectionsOperationResult.Success(tx.Id, tx.ReceiptNumber);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            return CollectionsOperationResult.Failure(ex.InnerException?.Message ?? ex.Message);
        }
    }

    public async Task<CollectionsOperationResult> ReplaceChequeTransactionAsync(
        ReplaceChequeTransactionInput input,
        CancellationToken cancellationToken = default)
    {
        if (input.NewMethod == TypeOfPayment.Cheque)
            return CollectionsOperationResult.Failure("Replacement payment method must be Cash or Bank Transfer.");
        if (input.Amount <= 0m)
            return CollectionsOperationResult.Failure("Replacement payment amount must be greater than zero.");

        using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var oldTx = await unitOfWork.Context.Set<PaymentTransaction>()
                .Include(t => t.ScheduledInstallment).ThenInclude(i => i.Contract).ThenInclude(c => c.Unit)
                .Include(t => t.ScheduledInstallment).ThenInclude(i => i.Transactions)
                .Include(t => t.Cheque)
                .FirstOrDefaultAsync(t => !t.IsDeleted
                    && t.Id == input.OriginalTransactionId
                    && t.ScheduledInstallmentId == input.ScheduledInstallmentId, cancellationToken);

            if (oldTx == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return CollectionsOperationResult.Failure("Original cheque transaction not found.");
            }
            if (oldTx.Method != TypeOfPayment.Cheque || oldTx.Status is not (PaymentTransactionStatus.Pending or PaymentTransactionStatus.Deposited))
            {
                await transaction.RollbackAsync(cancellationToken);
                return CollectionsOperationResult.Failure("Only pending or deposited cheques can be replaced.");
            }

            var installment = oldTx.ScheduledInstallment;
            if (installment.Status is ScheduledInstallmentStatus.FrozenLegal or ScheduledInstallmentStatus.BadDebt or ScheduledInstallmentStatus.Voided)
            {
                await transaction.RollbackAsync(cancellationToken);
                return CollectionsOperationResult.Failure($"Installment #{installment.InstallmentNumber} is {installment.Status} and cannot be replaced here.");
            }
            RecalculateInstallment(installment);
            if (input.Amount > installment.RemainingBalance)
            {
                await transaction.RollbackAsync(cancellationToken);
                return CollectionsOperationResult.Failure(
                    $"Amount AED {input.Amount:N2} exceeds remaining balance AED {installment.RemainingBalance:N2}.");
            }

            var projectId = installment.Contract.Unit.ProjectId;
            PropertyBankAccount? targetAccount;

            if (input.NewMethod == TypeOfPayment.Cash)
            {
                // Auto-route Cash swaps to the property's Cash account (ignoring any Bank account ID left in the dropdown)
                var requestedCashId = input.PropertyBankAccountId;
                if (requestedCashId.HasValue)
                {
                    var isCash = await unitOfWork.Context.Set<PropertyBankAccount>()
                        .AnyAsync(a => !a.IsDeleted && a.Id == requestedCashId.Value && a.ProjectId == projectId
                            && a.IsActive && a.AccountType == PropertyAccountType.Cash, cancellationToken);
                    if (!isCash) requestedCashId = null;
                }

                var (cashAccount, cashError) = await ResolvePropertyAccountAsync(
                    projectId, PropertyAccountType.Cash, requestedCashId, cancellationToken);
                if (cashError != null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return CollectionsOperationResult.Failure(cashError);
                }
                targetAccount = cashAccount;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(input.ReferenceNumber))
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return CollectionsOperationResult.Failure("Bank transfer reference number is required.");
                }

                var (bankAccount, bankError) = await ResolvePropertyAccountAsync(
                    projectId, PropertyAccountType.Bank, input.PropertyBankAccountId, cancellationToken);
                if (bankError != null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return CollectionsOperationResult.Failure(bankError);
                }
                targetAccount = bankAccount;
            }

            var reason = string.IsNullOrWhiteSpace(input.ReturnReason)
                ? "Cheque returned to tenant upon replacement payment"
                : input.ReturnReason.Trim();

            // 1. Preserve original cheque record (never delete) and mark Returned/Cancelled
            oldTx.Status = PaymentTransactionStatus.Cancelled;
            oldTx.ReturnedDate = input.ReturnDate;
            oldTx.ReturnReason = reason;
            if (oldTx.Cheque != null)
            {
                oldTx.Cheque.Status = ChequeStatus.Cancelled;
                oldTx.Cheque.ReturnedDate = input.ReturnDate;
                oldTx.Cheque.ReturnReason = reason;
            }

            // 2. Record new replacement payment transaction
            var receiptNumber = string.IsNullOrWhiteSpace(input.ReceiptNumber)
                ? GenerateReceiptNumber(installment.Id)
                : input.ReceiptNumber.Trim();

            var newTx = new PaymentTransaction
            {
                ScheduledInstallmentId = installment.Id,
                Method = input.NewMethod,
                Status = PaymentTransactionStatus.Cleared,
                Amount = input.Amount,
                TransactionDate = input.PaymentDate,
                ReceiptNumber = receiptNumber,
                ReferenceNumber = input.ReferenceNumber?.Trim() ?? string.Empty,
                PropertyBankAccountId = targetAccount?.Id,
                RequiresBankAccountTransaction = targetAccount != null,
                Notes = string.IsNullOrWhiteSpace(input.Notes)
                    ? $"Replacement payment for Cheque #{oldTx.ChequeNumber}"
                    : input.Notes.Trim()
            };

            unitOfWork.Context.Set<PaymentTransaction>().Add(newTx);
            unitOfWork.CommitChanges();

            oldTx.ReplacedByTransactionId = newTx.Id;

            if (newTx.RequiresBankAccountTransaction && targetAccount != null)
            {
                var desc = input.NewMethod == TypeOfPayment.Cash
                    ? $"Installment #{installment.InstallmentNumber} Replacement Cash ({newTx.ReceiptNumber}) for Cheque #{oldTx.ChequeNumber}"
                    : $"Installment #{installment.InstallmentNumber} Replacement Transfer ({newTx.ReferenceNumber}) for Cheque #{oldTx.ChequeNumber}";
                PostCreditToPropertyBankAccount(targetAccount.BankAccount, newTx, desc);
            }

            // 3. Recalculate installment status and sync legacy payment if fully covered
            RecalculateInstallment(installment);
            await SyncLegacyPaymentIfPaidAsync(installment, newTx, cancellationToken);

            unitOfWork.CommitChanges();
            await transaction.CommitAsync(cancellationToken);
            return CollectionsOperationResult.Success(newTx.Id, newTx.ReceiptNumber);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            return CollectionsOperationResult.Failure(ex.InnerException?.Message ?? ex.Message);
        }
    }

    private async Task<(PropertyBankAccount? Account, string? Error)> ResolvePropertyAccountAsync(
        int projectId,
        PropertyAccountType requiredType,
        int? requestedAccountId,
        CancellationToken cancellationToken)
    {
        if (requestedAccountId.HasValue)
        {
            var specific = await unitOfWork.Context.Set<PropertyBankAccount>()
                .Include(a => a.BankAccount)
                .FirstOrDefaultAsync(a => !a.IsDeleted
                    && a.Id == requestedAccountId.Value
                    && a.ProjectId == projectId
                    && a.IsActive
                    && a.AccountType == requiredType, cancellationToken);

            if (specific == null)
            {
                return (null, requiredType == PropertyAccountType.Cash
                    ? "Selected account is not an active Cash account for this property."
                    : "Selected account is not an active Bank account for this property.");
            }
            return (specific, null);
        }

        var defaultAccount = await unitOfWork.Context.Set<PropertyBankAccount>()
            .Include(a => a.BankAccount)
            .Where(a => !a.IsDeleted && a.ProjectId == projectId && a.IsActive && a.AccountType == requiredType)
            .OrderByDescending(a => a.IsDefault)
            .ThenBy(a => a.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (defaultAccount == null)
        {
            return (null, requiredType == PropertyAccountType.Cash
                ? "No active Cash account is configured for this property. Please add a Cash account on the Property Details page first."
                : "No active Bank account is configured for this property. Please add a Bank account on the Property Details page first.");
        }

        return (defaultAccount, null);
    }

    private void PostCreditToPropertyBankAccount(
        BankAccounts ledgerAccount,
        PaymentTransaction tx,
        string description)
    {
        var before = ledgerAccount.AccountValue;
        var after = before + tx.Amount;
        ledgerAccount.AccountValue = after;

        unitOfWork.BankAccountTransactionRepository.Add(new BankAccountTransaction
        {
            BankAccountId = ledgerAccount.Id,
            TransactionType = BankAccountTransactionType.InstallmentTransactionReceipt,
            Direction = BankAccountTransactionDirection.Credit,
            Amount = tx.Amount,
            BalanceBefore = before,
            BalanceAfter = after,
            TransactionDate = tx.TransactionDate,
            Description = description,
            PaymentTransactionId = tx.Id
        });
    }

    private static void RecalculateInstallment(ScheduledInstallment installment)
    {
        var paid = installment.Transactions
            .Where(t => !t.IsDeleted && t.Status == PaymentTransactionStatus.Cleared)
            .Sum(t => t.Amount);

        installment.PaidAmount = paid;
        installment.Status = paid <= 0m
            ? ScheduledInstallmentStatus.Due
            : paid >= installment.Amount
                ? ScheduledInstallmentStatus.Paid
                : ScheduledInstallmentStatus.PartiallyPaid;
    }

    private async Task SyncLegacyPaymentIfPaidAsync(
        ScheduledInstallment installment,
        PaymentTransaction latestTx,
        CancellationToken cancellationToken)
    {
        if (!installment.LegacyPaymentId.HasValue || installment.Status != ScheduledInstallmentStatus.Paid)
            return;

        var legacy = await unitOfWork.Context.Set<Models.Entities.Payment>()
            .FirstOrDefaultAsync(p => p.Id == installment.LegacyPaymentId.Value && !p.IsDeleted, cancellationToken);
        if (legacy == null || legacy.State == State.ClearPayment)
            return;

        if (latestTx.Method == TypeOfPayment.Cash)
        {
            var cash = new Cash
            {
                Amount = installment.Amount,
                ReceivedDate = latestTx.TransactionDate,
                BankStateAtt = string.Empty,
                DepositRecAtt = string.Empty,
                RequiresBankAccountTransaction = false
            };
            unitOfWork.CashRepository.Add(cash);
            unitOfWork.CommitChanges();

            legacy.ChqeueId = null;
            legacy.TransferId = null;
            legacy.CashId = cash.Id;
            legacy.TypeOfPayment = TypeOfPayment.Cash;
            legacy.State = State.ClearPayment;
        }
        else if (latestTx.Method == TypeOfPayment.BankTransfer)
        {
            var transfer = new Transfer
            {
                Amount = installment.Amount,
                DateOfCollect = latestTx.TransactionDate,
                TransferApprovalAtt = string.Empty,
                BankStateAtt = string.Empty,
                RequiresBankAccountTransaction = false
            };
            unitOfWork.BankTransferRepository.Add(transfer);
            unitOfWork.CommitChanges();

            legacy.ChqeueId = null;
            legacy.CashId = null;
            legacy.TransferId = transfer.Id;
            legacy.TypeOfPayment = TypeOfPayment.BankTransfer;
            legacy.State = State.ClearPayment;
        }
        else if (latestTx.Method == TypeOfPayment.Cheque && latestTx.ChequeId.HasValue)
        {
            legacy.CashId = null;
            legacy.TransferId = null;
            legacy.ChqeueId = latestTx.ChequeId;
            legacy.TypeOfPayment = TypeOfPayment.Cheque;
            legacy.State = State.ClearPayment;
        }

        var note = $"[Settled via Collections — Receipt {latestTx.ReceiptNumber}]";
        legacy.Notes = string.IsNullOrWhiteSpace(legacy.Notes) ? note : $"{legacy.Notes}\n{note}";
    }

    private static string GenerateReceiptNumber(int installmentId) =>
        $"RCP-{DateTime.UtcNow:yyyyMMdd}-{installmentId}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

    private static ScheduledInstallmentSummaryViewModel MapSummary(ScheduledInstallment item)
    {
        var activeTxs = item.Transactions.Where(t => !t.IsDeleted).ToList();
        return new ScheduledInstallmentSummaryViewModel
        {
            Id = item.Id,
            ContractId = item.ContractId,
            ContractReference = string.IsNullOrWhiteSpace(item.Contract.TawtheeqNo)
                ? $"Contract #{item.ContractId}"
                : item.Contract.TawtheeqNo,
            ProjectId = item.Contract.Unit.ProjectId,
            PropertyName = item.Contract.Unit.Project.Name,
            UnitName = item.Contract.Unit.Name,
            TenantName = $"{item.Contract.Tenant.FirstName} {item.Contract.Tenant.LastName}".Trim(),
            InstallmentNumber = item.InstallmentNumber,
            DueDate = item.DueDate,
            Amount = item.Amount,
            PaidAmount = item.PaidAmount,
            RemainingBalance = item.RemainingBalance,
            Status = item.Status,
            TransactionCount = activeTxs.Count,
            PendingChequeCount = activeTxs.Count(t =>
                t.Method == TypeOfPayment.Cheque
                && t.Status is PaymentTransactionStatus.Pending or PaymentTransactionStatus.Deposited)
        };
    }
}
