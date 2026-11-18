using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;

namespace HossamFullAuth.Services.Accounts;

public sealed class PropertyBankAccountResolver(IUnitOfWork unitOfWork)
    : IPropertyBankAccountResolver
{
    public BankAccounts? ResolveForProject(int projectId)
    {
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
}
