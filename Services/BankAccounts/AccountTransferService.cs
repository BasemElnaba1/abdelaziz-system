using System.Data;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.ViewModels.Account;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Accounts;

public sealed class AccountTransferService(
    IUnitOfWork unitOfWork,
    AppDbContext context,
    ICurrentUser currentUser,
    IFileStorageService fileStorageService) : IAccountTransferService
{
    public async Task<decimal?> GetAccountBalanceAsync(
        int accountId,
        CancellationToken cancellationToken = default)
    {
        var account = await context.BankAccounts.AsNoTracking()
            .Where(a => a.Id == accountId && !a.IsDeleted)
            .Select(a => new { a.Id, a.AccountValue })
            .SingleOrDefaultAsync(cancellationToken);
        if (account == null)
            return null;

        var baseline = await context.BankAccountLedgerBaselines.AsNoTracking()
            .Where(b => b.BankAccountId == accountId)
            .Select(b => (decimal?)b.OpeningBalance)
            .FirstOrDefaultAsync(cancellationToken);

        if (!baseline.HasValue)
            return account.AccountValue;

        var transactions = await context.BankAccountTransactions.AsNoTracking()
            .Where(t => t.BankAccountId == accountId && !t.IsDeleted)
            .Select(t => new { t.Direction, t.Amount })
            .ToListAsync(cancellationToken);

        var computed = baseline.Value;
        foreach (var tx in transactions)
        {
            computed += tx.Direction == BankAccountTransactionDirection.Credit
                ? tx.Amount
                : -tx.Amount;
        }

        return computed;
    }

    public async Task<AccountTransferWorkspaceViewModel> GetWorkspaceAsync(
        int? projectId = null,
        int? accountId = null,
        AccountTransferStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var projects = await context.Projects.AsNoTracking()
            .Where(p => !p.IsDeleted)
            .OrderBy(p => p.Name)
            .Select(p => new { p.Id, p.Name, p.BankAccountsId })
            .ToListAsync(cancellationToken);

        var allBankAccounts = await context.BankAccounts.AsNoTracking()
            .Where(a => !a.IsDeleted)
            .OrderBy(a => a.AccountType)
            .ThenBy(a => a.AccountName)
            .ToListAsync(cancellationToken);

        var accountsById = allBankAccounts.ToDictionary(a => a.Id);

        var propertyLinks = await context.PropertyBankAccounts.AsNoTracking()
            .Where(l => !l.IsDeleted && l.IsActive)
            .OrderByDescending(l => l.IsDefault)
            .ThenBy(l => l.Id)
            .ToListAsync(cancellationToken);

        var linksByProject = propertyLinks
            .GroupBy(l => l.ProjectId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var summaries = new List<PropertyCashBoxSummaryViewModel>();
        foreach (var proj in projects)
        {
            var links = linksByProject.TryGetValue(proj.Id, out var list) ? list : [];

            var primaryLink = links.FirstOrDefault(l =>
                l.RoutingRole == RoutingRole.PrimaryBank
                && l.AccountType == PropertyAccountType.Bank
                && accountsById.TryGetValue(l.BankAccountId, out var ba)
                && ba.AccountType == PropertyAccountType.Bank);

            BankAccounts? primaryAcct = null;
            if (primaryLink != null && accountsById.TryGetValue(primaryLink.BankAccountId, out var linkedPrimary))
            {
                primaryAcct = linkedPrimary;
            }
            else if (proj.BankAccountsId.HasValue
                && accountsById.TryGetValue(proj.BankAccountsId.Value, out var legacyPrimary)
                && legacyPrimary.AccountType == PropertyAccountType.Bank)
            {
                primaryAcct = legacyPrimary;
            }

            var cashLink = links.FirstOrDefault(l =>
                l.RoutingRole == RoutingRole.CashCollection
                && l.AccountType == PropertyAccountType.Cash
                && accountsById.TryGetValue(l.BankAccountId, out var ca)
                && ca.AccountType == PropertyAccountType.Cash);

            BankAccounts? cashAcct = cashLink != null && accountsById.TryGetValue(cashLink.BankAccountId, out var linkedCash)
                ? linkedCash
                : null;

            summaries.Add(new PropertyCashBoxSummaryViewModel
            {
                ProjectId = proj.Id,
                PropertyName = proj.Name,
                PrimaryBankAccountId = primaryAcct?.Id,
                PrimaryBankAccountName = primaryAcct?.AccountName,
                PrimaryBankBalance = primaryAcct?.AccountValue ?? 0m,
                CashBoxAccountId = cashAcct?.Id,
                CashBoxAccountName = cashAcct?.AccountName,
                CashBoxBalance = cashAcct?.AccountValue ?? 0m
            });
        }

        var transfersQuery = context.AccountTransfers.AsNoTracking()
            .Include(t => t.Project)
            .Include(t => t.FromAccount)
            .Include(t => t.ToAccount)
            .Include(t => t.CreatedBy)
            .Where(t => !t.IsDeleted);

        if (projectId.HasValue)
            transfersQuery = transfersQuery.Where(t => t.ProjectId == projectId.Value);
        if (accountId.HasValue)
            transfersQuery = transfersQuery.Where(t => t.FromAccountId == accountId.Value || t.ToAccountId == accountId.Value);
        if (status.HasValue)
            transfersQuery = transfersQuery.Where(t => t.Status == status.Value);

        var transfers = await transfersQuery
            .OrderByDescending(t => t.TransferDate)
            .ThenByDescending(t => t.Id)
            .ToListAsync(cancellationToken);

        var reversedByIds = transfers
            .Where(t => !string.IsNullOrWhiteSpace(t.ReversedBy))
            .Select(t => t.ReversedBy!)
            .Distinct()
            .ToArray();

        var userNames = reversedByIds.Length == 0
            ? new Dictionary<string, string>()
            : await context.Users.AsNoTracking()
                .Where(u => reversedByIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => string.IsNullOrWhiteSpace(u.FullName) ? (u.UserName ?? u.Id) : u.FullName, cancellationToken);

        var rows = transfers.Select(t => new AccountTransferRowViewModel
        {
            Id = t.Id,
            ProjectId = t.ProjectId,
            PropertyName = t.Project?.Name ?? "—",
            FromAccountId = t.FromAccountId,
            FromAccountName = t.FromAccount.AccountName,
            ToAccountId = t.ToAccountId,
            ToAccountName = t.ToAccount.AccountName,
            Amount = t.Amount,
            TransferDate = t.TransferDate,
            ReferenceNumber = t.ReferenceNumber,
            AttachmentPath = t.AttachmentPath,
            Notes = t.Notes,
            Status = t.Status,
            CreatedByName = t.CreatedBy?.FullName ?? t.CreatedBy?.UserName ?? t.CreatedByUser,
            CreatedAt = t.CreatedAt,
            ReversedByName = t.ReversedBy != null && userNames.TryGetValue(t.ReversedBy, out var revName) ? revName : t.ReversedBy,
            ReversedAt = t.ReversedAt,
            ReversalReason = t.ReversalReason
        }).ToList();

        return new AccountTransferWorkspaceViewModel
        {
            FilterProjectId = projectId,
            FilterAccountId = accountId,
            FilterStatus = status,
            PropertySummaries = summaries,
            RealBankAccounts = allBankAccounts
                .Where(a => a.AccountType == PropertyAccountType.Bank)
                .Select(a => new BankAccountOptionItem(a.Id, a.AccountName, a.AccountType, a.BankName, a.AccountValue))
                .ToList(),
            AllFilterAccounts = allBankAccounts
                .Select(a => new BankAccountOptionItem(a.Id, a.AccountName, a.AccountType, a.BankName, a.AccountValue))
                .ToList(),
            FilterProperties = projects.Select(p => new PropertyFilterOptionItem(p.Id, p.Name)).ToList(),
            Transfers = rows
        };
    }

    public async Task<AccountTransferOperationResult> CreateTransferAsync(
        CreateAccountTransferInput input,
        CancellationToken cancellationToken = default)
    {
        if (input.Amount <= 0m)
            return AccountTransferOperationResult.Failure("Transfer amount must be greater than zero.");

        if (input.FromAccountId <= 0 || input.ToAccountId <= 0)
            return AccountTransferOperationResult.Failure("Select both a source Cash Box and a destination Bank Account.");

        if (input.FromAccountId == input.ToAccountId)
            return AccountTransferOperationResult.Failure("Source and destination accounts must be different.");

        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUser.UserId))
            return AccountTransferOperationResult.Failure("Your session has expired. Sign in and try again.");

        string? savedAttachment = null;
        using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var fromAccount = await context.BankAccounts
                .FirstOrDefaultAsync(a => a.Id == input.FromAccountId && !a.IsDeleted, cancellationToken);
            if (fromAccount == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return AccountTransferOperationResult.Failure("Source account not found.");
            }
            if (fromAccount.AccountType != PropertyAccountType.Cash)
            {
                await transaction.RollbackAsync(cancellationToken);
                return AccountTransferOperationResult.Failure("Source account must be a Cash Box (Cash account).");
            }

            var toAccount = await context.BankAccounts
                .FirstOrDefaultAsync(a => a.Id == input.ToAccountId && !a.IsDeleted, cancellationToken);
            if (toAccount == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return AccountTransferOperationResult.Failure("Destination bank account not found.");
            }
            if (toAccount.AccountType != PropertyAccountType.Bank)
            {
                await transaction.RollbackAsync(cancellationToken);
                return AccountTransferOperationResult.Failure("Destination account must be an active Bank account.");
            }

            if (input.Amount > fromAccount.AccountValue)
            {
                await transaction.RollbackAsync(cancellationToken);
                return AccountTransferOperationResult.Failure(
                    $"Insufficient balance in '{fromAccount.AccountName}'. Available: AED {fromAccount.AccountValue:N2}, requested: AED {input.Amount:N2}.");
            }

            int? resolvedProjectId = input.ProjectId;
            if (!resolvedProjectId.HasValue)
            {
                resolvedProjectId = await context.PropertyBankAccounts.AsNoTracking()
                    .Where(l => !l.IsDeleted && l.IsActive && l.RoutingRole == RoutingRole.CashCollection && l.BankAccountId == fromAccount.Id)
                    .Select(l => (int?)l.ProjectId)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            if (input.Attachment != null)
            {
                savedAttachment = fileStorageService.Save(input.Attachment, "account-transfers");
            }

            var userId = currentUser.UserId!;
            var now = DateTime.UtcNow;
            var reference = input.ReferenceNumber?.Trim() ?? string.Empty;
            var notes = input.Notes?.Trim() ?? string.Empty;
            var transferDate = input.TransferDate == default ? DateTime.Today : input.TransferDate.Date;

            var transfer = new AccountTransfer
            {
                ProjectId = resolvedProjectId,
                FromAccountId = fromAccount.Id,
                ToAccountId = toAccount.Id,
                Amount = input.Amount,
                TransferDate = transferDate,
                ReferenceNumber = reference,
                AttachmentPath = savedAttachment ?? string.Empty,
                Notes = notes,
                Status = AccountTransferStatus.Posted,
                CreatedAt = now,
                CreatedByUser = userId,
                UpdatedByUser = userId
            };

            context.AccountTransfers.Add(transfer);
            await context.SaveChangesAsync(cancellationToken);

            var refSuffix = string.IsNullOrWhiteSpace(reference) ? string.Empty : $" (Ref: {reference})";

            var fromBefore = fromAccount.AccountValue;
            fromAccount.AccountValue = fromBefore - input.Amount;
            context.BankAccountTransactions.Add(new BankAccountTransaction
            {
                BankAccountId = fromAccount.Id,
                TransactionType = BankAccountTransactionType.InternalTransferOut,
                Direction = BankAccountTransactionDirection.Debit,
                Amount = input.Amount,
                BalanceBefore = fromBefore,
                BalanceAfter = fromAccount.AccountValue,
                TransactionDate = transferDate,
                Description = $"Cash sweep to {toAccount.AccountName}{refSuffix}",
                AccountTransferId = transfer.Id,
                CreatedByUser = userId,
                UpdatedByUser = userId
            });

            var toBefore = toAccount.AccountValue;
            toAccount.AccountValue = toBefore + input.Amount;
            context.BankAccountTransactions.Add(new BankAccountTransaction
            {
                BankAccountId = toAccount.Id,
                TransactionType = BankAccountTransactionType.InternalTransferIn,
                Direction = BankAccountTransactionDirection.Credit,
                Amount = input.Amount,
                BalanceBefore = toBefore,
                BalanceAfter = toAccount.AccountValue,
                TransactionDate = transferDate,
                Description = $"Cash deposit from {fromAccount.AccountName}{refSuffix}",
                AccountTransferId = transfer.Id,
                CreatedByUser = userId,
                UpdatedByUser = userId
            });

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return AccountTransferOperationResult.Success(transfer.Id);
        }
        catch (FileValidationException ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(savedAttachment)) fileStorageService.Delete(savedAttachment);
            return AccountTransferOperationResult.Failure(ex.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(savedAttachment)) fileStorageService.Delete(savedAttachment);
            return AccountTransferOperationResult.Failure("One of the selected accounts was modified concurrently. Reload and try again.");
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(savedAttachment)) fileStorageService.Delete(savedAttachment);
            return AccountTransferOperationResult.Failure(ex.InnerException?.Message ?? ex.Message);
        }
    }

    public async Task<AccountTransferOperationResult> ReverseTransferAsync(
        int transferId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        var trimmedReason = reason?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedReason))
            return AccountTransferOperationResult.Failure("Enter a reversal reason.");

        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUser.UserId))
            return AccountTransferOperationResult.Failure("Your session has expired. Sign in and try again.");

        using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var transfer = await context.AccountTransfers
                .Include(t => t.FromAccount)
                .Include(t => t.ToAccount)
                .FirstOrDefaultAsync(t => t.Id == transferId && !t.IsDeleted, cancellationToken);

            if (transfer == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return AccountTransferOperationResult.Failure("Transfer record not found.");
            }
            if (transfer.Status == AccountTransferStatus.Reversed)
            {
                await transaction.RollbackAsync(cancellationToken);
                return AccountTransferOperationResult.Failure("This transfer has already been reversed.");
            }

            if (transfer.ToAccount.AccountValue < transfer.Amount)
            {
                await transaction.RollbackAsync(cancellationToken);
                return AccountTransferOperationResult.Failure(
                    $"Cannot reverse transfer #{transfer.Id}: destination account '{transfer.ToAccount.AccountName}' has an available balance of AED {transfer.ToAccount.AccountValue:N2}, which is less than AED {transfer.Amount:N2}.");
            }

            var userId = currentUser.UserId!;
            var now = DateTime.UtcNow;

            transfer.Status = AccountTransferStatus.Reversed;
            transfer.ReversedBy = userId;
            transfer.ReversedAt = now;
            transfer.ReversalReason = trimmedReason;
            transfer.UpdatedByUser = userId;
            transfer.UpdatedDate = DateTime.Now;

            var fromBefore = transfer.FromAccount.AccountValue;
            transfer.FromAccount.AccountValue = fromBefore + transfer.Amount;
            context.BankAccountTransactions.Add(new BankAccountTransaction
            {
                BankAccountId = transfer.FromAccountId,
                TransactionType = BankAccountTransactionType.InternalTransferReversalIn,
                Direction = BankAccountTransactionDirection.Credit,
                Amount = transfer.Amount,
                BalanceBefore = fromBefore,
                BalanceAfter = transfer.FromAccount.AccountValue,
                TransactionDate = DateTime.Today,
                Description = $"Reversal of transfer #{transfer.Id} from {transfer.ToAccount.AccountName}: {trimmedReason}",
                AccountTransferId = transfer.Id,
                CreatedByUser = userId,
                UpdatedByUser = userId
            });

            var toBefore = transfer.ToAccount.AccountValue;
            transfer.ToAccount.AccountValue = toBefore - transfer.Amount;
            context.BankAccountTransactions.Add(new BankAccountTransaction
            {
                BankAccountId = transfer.ToAccountId,
                TransactionType = BankAccountTransactionType.InternalTransferReversalOut,
                Direction = BankAccountTransactionDirection.Debit,
                Amount = transfer.Amount,
                BalanceBefore = toBefore,
                BalanceAfter = transfer.ToAccount.AccountValue,
                TransactionDate = DateTime.Today,
                Description = $"Reversal of transfer #{transfer.Id} back to {transfer.FromAccount.AccountName}: {trimmedReason}",
                AccountTransferId = transfer.Id,
                CreatedByUser = userId,
                UpdatedByUser = userId
            });

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return AccountTransferOperationResult.Success(transfer.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return AccountTransferOperationResult.Failure("The transfer or an account was modified concurrently. Reload and try again.");
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            return AccountTransferOperationResult.Failure(ex.InnerException?.Message ?? ex.Message);
        }
    }

    public async Task<string?> GetAttachmentPathAsync(
        int transferId,
        CancellationToken cancellationToken = default) =>
        await context.AccountTransfers.AsNoTracking()
            .Where(t => t.Id == transferId && !t.IsDeleted)
            .Select(t => t.AttachmentPath)
            .FirstOrDefaultAsync(cancellationToken);
}
