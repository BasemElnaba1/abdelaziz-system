using System.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Report;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Accounts;

public sealed class PropertyBankAccountService(IUnitOfWork unitOfWork)
    : IPropertyBankAccountService
{
    public async Task<IReadOnlyList<PropertyBankAccount>> GetAccountsForProjectAsync(
        int projectId,
        CancellationToken cancellationToken = default) =>
        await unitOfWork.Context.Set<PropertyBankAccount>()
            .AsNoTracking()
            .Include(a => a.BankAccount)
            .Where(a => !a.IsDeleted && a.ProjectId == projectId)
            .OrderBy(a => a.AccountType)
            .ThenByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.IsActive)
            .ThenBy(a => a.Id)
            .ToListAsync(cancellationToken);

    public async Task<PropertyAccountsReportViewModel> GetAccountsReportAsync(
        int? projectId = null,
        PropertyAccountType? accountType = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        var accountsQuery = unitOfWork.Context.Set<PropertyBankAccount>()
            .AsNoTracking()
            .Include(a => a.Project)
            .Include(a => a.BankAccount)
            .Where(a => !a.IsDeleted && !a.Project.IsDeleted);

        if (projectId.HasValue)
            accountsQuery = accountsQuery.Where(a => a.ProjectId == projectId.Value);
        if (accountType.HasValue)
            accountsQuery = accountsQuery.Where(a => a.AccountType == accountType.Value);

        var accounts = await accountsQuery
            .OrderBy(a => a.Project.Name)
            .ThenBy(a => a.AccountType)
            .ThenByDescending(a => a.IsDefault)
            .ThenBy(a => a.Id)
            .ToListAsync(cancellationToken);

        var accountIds = accounts.Select(a => a.Id).ToArray();
        var txQuery = unitOfWork.Context.Set<PaymentTransaction>()
            .AsNoTracking()
            .Include(t => t.ScheduledInstallment).ThenInclude(i => i.Contract).ThenInclude(c => c.Tenant)
            .Include(t => t.ScheduledInstallment).ThenInclude(i => i.Contract).ThenInclude(c => c.Unit)
            .Where(t => !t.IsDeleted && t.PropertyBankAccountId.HasValue && accountIds.Contains(t.PropertyBankAccountId.Value));

        if (fromDate.HasValue)
            txQuery = txQuery.Where(t => t.TransactionDate >= fromDate.Value.Date);
        if (toDate.HasValue)
            txQuery = txQuery.Where(t => t.TransactionDate <= toDate.Value.Date.AddDays(1).AddTicks(-1));

        var transactions = await txQuery
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.Id)
            .ToListAsync(cancellationToken);

        var txByAccount = transactions
            .GroupBy(t => t.PropertyBankAccountId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var properties = await unitOfWork.Context.Set<Models.Entities.Project>()
            .AsNoTracking()
            .Where(p => !p.IsDeleted)
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        var summaries = accounts.Select(acct =>
        {
            var acctTxs = txByAccount.TryGetValue(acct.Id, out var list) ? list : [];
            var clearedTotal = acctTxs
                .Where(t => t.Status == PaymentTransactionStatus.Cleared)
                .Sum(t => t.Amount);
            var pendingCheques = acctTxs
                .Where(t => t.Method == TypeOfPayment.Cheque
                    && t.Status is PaymentTransactionStatus.Pending or PaymentTransactionStatus.Deposited)
                .ToList();

            return new PropertyAccountSummaryItemViewModel
            {
                Id = acct.Id,
                ProjectId = acct.ProjectId,
                PropertyName = acct.Project.Name,
                BankAccountId = acct.BankAccountId,
                AccountType = acct.AccountType,
                AccountName = acct.AccountName,
                BankName = acct.BankName,
                AccountNumberOrIban = acct.AccountNumberOrIban,
                Branch = acct.Branch,
                IsDefault = acct.IsDefault,
                IsActive = acct.IsActive,
                CurrentBalance = acct.BankAccount?.AccountValue ?? 0m,
                TotalCollected = clearedTotal,
                PendingChequesCount = pendingCheques.Count,
                PendingChequesAmount = pendingCheques.Sum(c => c.Amount),
                Transactions = acctTxs.Select(t => new PropertyAccountTransactionRowViewModel
                {
                    TransactionId = t.Id,
                    ScheduledInstallmentId = t.ScheduledInstallmentId,
                    InstallmentNumber = t.ScheduledInstallment.InstallmentNumber,
                    ContractId = t.ScheduledInstallment.ContractId,
                    ContractReference = string.IsNullOrWhiteSpace(t.ScheduledInstallment.Contract.TawtheeqNo)
                        ? $"Contract #{t.ScheduledInstallment.ContractId}"
                        : t.ScheduledInstallment.Contract.TawtheeqNo,
                    UnitName = t.ScheduledInstallment.Contract.Unit.Name,
                    TenantName = $"{t.ScheduledInstallment.Contract.Tenant.FirstName} {t.ScheduledInstallment.Contract.Tenant.LastName}".Trim(),
                    TransactionDate = t.TransactionDate,
                    Method = t.Method,
                    Status = t.Status,
                    Amount = t.Amount,
                    ReferenceOrChequeNumber = t.Method == TypeOfPayment.Cheque
                        ? $"Chq #{t.ChequeNumber} ({t.ChequeBankName})"
                        : t.ReferenceNumber,
                    ReceiptNumber = t.ReceiptNumber,
                    Notes = t.Notes
                }).ToList()
            };
        }).ToList();

        return new PropertyAccountsReportViewModel
        {
            FilterProjectId = projectId,
            FilterAccountType = accountType,
            FromDate = fromDate,
            ToDate = toDate,
            Properties = properties,
            Accounts = summaries
        };
    }

    public async Task<PropertyBankAccountOperationResult> AddAccountAsync(
        int projectId,
        string bankName,
        string accountName,
        string accountNumberOrIban,
        string branch,
        bool isDefault,
        decimal openingBalance = 0m,
        PropertyAccountType accountType = PropertyAccountType.Bank,
        CancellationToken cancellationToken = default)
    {
        if (accountType == PropertyAccountType.Bank)
        {
            if (string.IsNullOrWhiteSpace(bankName))
                return PropertyBankAccountOperationResult.Failure("Bank name is required for a Bank account.");
            if (string.IsNullOrWhiteSpace(accountName))
                return PropertyBankAccountOperationResult.Failure("Account name is required.");
            if (string.IsNullOrWhiteSpace(accountNumberOrIban))
                return PropertyBankAccountOperationResult.Failure("Account number or IBAN is required for a Bank account.");
        }
        if (openingBalance < 0m)
            return PropertyBankAccountOperationResult.Failure("Opening balance cannot be negative.");

        using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var project = await unitOfWork.Context.Set<Models.Entities.Project>()
                .FirstOrDefaultAsync(p => p.Id == projectId && !p.IsDeleted, cancellationToken);
            if (project == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return PropertyBankAccountOperationResult.Failure("Property not found.");
            }

            var resolvedAccountName = string.IsNullOrWhiteSpace(accountName)
                ? (accountType == PropertyAccountType.Cash ? $"{project.Name} (Cash)" : project.Name)
                : accountName.Trim();
            var resolvedBankName = accountType == PropertyAccountType.Cash
                ? (string.IsNullOrWhiteSpace(bankName) ? "Cash" : bankName.Trim())
                : bankName.Trim();
            var resolvedAccountNo = accountNumberOrIban?.Trim() ?? string.Empty;

            var existingSameType = await unitOfWork.Context.Set<PropertyBankAccount>()
                .Where(a => !a.IsDeleted && a.ProjectId == projectId && a.AccountType == accountType)
                .ToListAsync(cancellationToken);

            if (accountType == PropertyAccountType.Cash && existingSameType.Any(a => a.IsActive && a.RoutingRole == RoutingRole.CashCollection))
            {
                await transaction.RollbackAsync(cancellationToken);
                return PropertyBankAccountOperationResult.Failure(
                    "This property already has an active Cash Box (Cash Collection Account). Deactivate or reuse the existing Cash Box.");
            }

            var makeDefault = accountType == PropertyAccountType.Cash || isDefault || !existingSameType.Any(a => a.IsActive);
            if (makeDefault && accountType == PropertyAccountType.Bank)
            {
                foreach (var existing in existingSameType.Where(a => a.IsDefault || a.RoutingRole == RoutingRole.PrimaryBank))
                {
                    existing.IsDefault = false;
                    existing.RoutingRole = RoutingRole.Extra;
                }
            }

            var ledgerLabel = accountType == PropertyAccountType.Cash
                ? resolvedAccountName
                : $"{resolvedAccountName} ({resolvedBankName})";

            var ledgerAccount = new BankAccounts
            {
                AccountName = ledgerLabel,
                AccountValue = 0m,
                AccountType = accountType,
                BankName = accountType == PropertyAccountType.Cash ? string.Empty : resolvedBankName,
                AccountNumberOrIban = accountType == PropertyAccountType.Cash ? string.Empty : resolvedAccountNo,
                Branch = accountType == PropertyAccountType.Cash ? string.Empty : (branch?.Trim() ?? string.Empty)
            };
            unitOfWork.BankAccountRepository.Add(ledgerAccount);
            unitOfWork.CommitChanges();

            if (openingBalance > 0m)
            {
                ledgerAccount.AccountValue = openingBalance;
                unitOfWork.BankAccountTransactionRepository.Add(new BankAccountTransaction
                {
                    BankAccountId = ledgerAccount.Id,
                    TransactionType = BankAccountTransactionType.OpeningBalance,
                    Direction = BankAccountTransactionDirection.Credit,
                    Amount = openingBalance,
                    BalanceBefore = 0m,
                    BalanceAfter = openingBalance,
                    TransactionDate = DateTime.Today,
                    Description = $"Opening balance for {resolvedAccountName}"
                });
            }

            var routingRole = accountType == PropertyAccountType.Cash
                ? RoutingRole.CashCollection
                : (makeDefault ? RoutingRole.PrimaryBank : RoutingRole.Extra);

            var propertyAccount = new PropertyBankAccount
            {
                ProjectId = projectId,
                BankAccountId = ledgerAccount.Id,
                AccountType = accountType,
                RoutingRole = routingRole,
                BankName = resolvedBankName,
                AccountName = resolvedAccountName,
                AccountNumberOrIban = resolvedAccountNo,
                Branch = branch?.Trim() ?? string.Empty,
                IsActive = true,
                IsDefault = makeDefault
            };

            unitOfWork.Context.Set<PropertyBankAccount>().Add(propertyAccount);

            if (accountType == PropertyAccountType.Bank && (makeDefault || !project.BankAccountsId.HasValue))
            {
                project.BankAccountsId = ledgerAccount.Id;
            }

            unitOfWork.CommitChanges();
            await transaction.CommitAsync(cancellationToken);
            return PropertyBankAccountOperationResult.Success(propertyAccount.Id);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            return PropertyBankAccountOperationResult.Failure(ex.InnerException?.Message ?? ex.Message);
        }
    }

    public async Task<PropertyBankAccountOperationResult> SetDefaultAsync(
        int projectId,
        int propertyBankAccountId,
        CancellationToken cancellationToken = default)
    {
        using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var project = await unitOfWork.Context.Set<Models.Entities.Project>()
                .FirstOrDefaultAsync(p => p.Id == projectId && !p.IsDeleted, cancellationToken);
            if (project == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return PropertyBankAccountOperationResult.Failure("Property not found.");
            }

            var target = await unitOfWork.Context.Set<PropertyBankAccount>()
                .FirstOrDefaultAsync(a => !a.IsDeleted && a.ProjectId == projectId && a.Id == propertyBankAccountId, cancellationToken);
            if (target == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return PropertyBankAccountOperationResult.Failure("Property account not found.");
            }

            var sameTypeAccounts = await unitOfWork.Context.Set<PropertyBankAccount>()
                .Where(a => !a.IsDeleted && a.ProjectId == projectId && a.AccountType == target.AccountType)
                .ToListAsync(cancellationToken);

            foreach (var account in sameTypeAccounts)
            {
                var isTarget = account.Id == target.Id;
                account.IsDefault = isTarget;
                if (target.AccountType == PropertyAccountType.Bank)
                    account.RoutingRole = isTarget ? RoutingRole.PrimaryBank : RoutingRole.Extra;
            }

            target.IsActive = true;
            if (target.AccountType == PropertyAccountType.Bank)
                project.BankAccountsId = target.BankAccountId;

            unitOfWork.CommitChanges();
            await transaction.CommitAsync(cancellationToken);
            return PropertyBankAccountOperationResult.Success(target.Id);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            return PropertyBankAccountOperationResult.Failure(ex.InnerException?.Message ?? ex.Message);
        }
    }

    public async Task<PropertyBankAccountOperationResult> SetActiveAsync(
        int projectId,
        int propertyBankAccountId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var target = await unitOfWork.Context.Set<PropertyBankAccount>()
            .FirstOrDefaultAsync(a => !a.IsDeleted && a.ProjectId == projectId && a.Id == propertyBankAccountId, cancellationToken);
        if (target == null)
            return PropertyBankAccountOperationResult.Failure("Property account not found.");

        if (!isActive && target.IsDefault)
            return PropertyBankAccountOperationResult.Failure("Cannot deactivate the default account. Set another account of the same type as default first.");

        target.IsActive = isActive;
        unitOfWork.CommitChanges();
        return PropertyBankAccountOperationResult.Success(target.Id);
    }
}
