using HossamFullAuth.Data;
using HossamFullAuth.ViewModels.Account;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Accounts;

public sealed class BankAccountSelectionService(AppDbContext context) : IBankAccountSelectionService
{
    public IReadOnlyList<BankAccountSelectionOptionViewModel> GetAll() =>
        Map(context.BankAccounts.AsNoTracking()
            .Where(account => !account.IsDeleted));

    public IReadOnlyList<BankAccountSelectionOptionViewModel> GetForProject(int projectId) =>
        Map(BuildProjectAccountQuery(projectId));

    public async Task<IReadOnlyList<BankAccountSelectionOptionViewModel>> GetForProjectAsync(
        int projectId,
        CancellationToken cancellationToken = default)
    {
        var query = BuildProjectAccountQuery(projectId);
        return await query
            .OrderBy(account => account.AccountName)
            .Select(account => new BankAccountSelectionOptionViewModel(
                account.Id,
                account.AccountName,
                account.AccountValue))
            .ToListAsync(cancellationToken);
    }

    public bool IsActive(int accountId) =>
        context.BankAccounts.AsNoTracking()
            .Any(account => account.Id == accountId
                            && !account.IsDeleted);

    public bool IsAllowedForProject(int accountId, int projectId) =>
        BuildProjectAccountQuery(projectId).Any(account => account.Id == accountId);

    private IQueryable<Models.Entities.BankAccounts> BuildProjectAccountQuery(int projectId)
    {
        var accountId = context.Projects.AsNoTracking()
            .Where(item => item.Id == projectId && !item.IsDeleted)
            .Select(item => item.BankAccountsId)
            .SingleOrDefault();
        if (!accountId.HasValue)
            return context.BankAccounts.AsNoTracking().Where(_ => false);
        return context.BankAccounts.AsNoTracking()
            .Where(account => !account.IsDeleted && account.Id == accountId.Value);
    }

    private static IReadOnlyList<BankAccountSelectionOptionViewModel> Map(
        IQueryable<Models.Entities.BankAccounts> query) => query
        .OrderBy(account => account.AccountName)
        .Select(account => new BankAccountSelectionOptionViewModel(
            account.Id,
            account.AccountName,
            account.AccountValue))
        .ToList();
}
