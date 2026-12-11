using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Accounts;

public sealed class PropertyBankAccountResolver(IUnitOfWork unitOfWork)
    : IPropertyBankAccountResolver
{
    public BankAccounts? ResolveForProject(int projectId)
    {
        var defaultPropertyAccount = GetDefaultPropertyAccountForProject(projectId);
        if (defaultPropertyAccount != null)
        {
            return defaultPropertyAccount.BankAccount
                ?? unitOfWork.BankAccountRepository.Get(defaultPropertyAccount.BankAccountId);
        }

        var project = unitOfWork.ProjectRepository.Get(projectId);
        return project?.BankAccountsId is int accountId
            ? unitOfWork.BankAccountRepository.Get(accountId)
            : null;
    }

    public BankAccounts? ResolveForPayment(Models.Entities.Payment payment)
    {
        var projectId = payment.Contract?.Unit?.ProjectId;
        return projectId.HasValue ? ResolveForProject(projectId.Value) : null;
    }

    public IReadOnlyList<PropertyBankAccount> GetActiveAccountsForProject(
        int projectId,
        PropertyAccountType? accountType = null)
    {
        var query = unitOfWork.Context.Set<PropertyBankAccount>()
            .AsNoTracking()
            .Include(a => a.BankAccount)
            .Where(a => !a.IsDeleted && a.ProjectId == projectId && a.IsActive);

        if (accountType.HasValue)
            query = query.Where(a => a.AccountType == accountType.Value);

        return query
            .OrderBy(a => a.AccountType)
            .ThenByDescending(a => a.IsDefault)
            .ThenBy(a => a.Id)
            .ToList();
    }

    public PropertyBankAccount? GetDefaultPropertyAccountForProject(int projectId) =>
        unitOfWork.Context.Set<PropertyBankAccount>()
            .Include(a => a.BankAccount)
            .Where(a => !a.IsDeleted && a.ProjectId == projectId && a.IsActive
                && a.RoutingRole == RoutingRole.PrimaryBank && a.AccountType == PropertyAccountType.Bank)
            .OrderByDescending(a => a.IsDefault)
            .ThenBy(a => a.Id)
            .FirstOrDefault();

    public PropertyBankAccount? GetDefaultCashAccountForProject(int projectId) =>
        unitOfWork.Context.Set<PropertyBankAccount>()
            .Include(a => a.BankAccount)
            .Where(a => !a.IsDeleted && a.ProjectId == projectId && a.IsActive
                && a.RoutingRole == RoutingRole.CashCollection && a.AccountType == PropertyAccountType.Cash)
            .OrderByDescending(a => a.IsDefault)
            .ThenBy(a => a.Id)
            .FirstOrDefault();
}
