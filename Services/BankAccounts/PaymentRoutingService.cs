using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Accounts;

public sealed class PaymentRoutingService(IUnitOfWork unitOfWork) : IPaymentRoutingService
{
    public PaymentRoutingResult ResolveDestination(int projectId, TypeOfPayment method)
    {
        var project = unitOfWork.ProjectRepository.Get(projectId);
        if (project == null || project.IsDeleted)
            return PaymentRoutingResult.Failure("Property not found.");

        if (method == TypeOfPayment.Cash)
        {
            var cashLink = unitOfWork.Context.Set<PropertyBankAccount>()
                .Include(a => a.BankAccount)
                .Where(a => !a.IsDeleted
                    && a.ProjectId == projectId
                    && a.IsActive
                    && a.RoutingRole == RoutingRole.CashCollection
                    && a.AccountType == PropertyAccountType.Cash)
                .OrderByDescending(a => a.IsDefault)
                .ThenBy(a => a.Id)
                .FirstOrDefault();

            if (cashLink?.BankAccount != null
                && !cashLink.BankAccount.IsDeleted
                && cashLink.BankAccount.AccountType == PropertyAccountType.Cash)
            {
                return PaymentRoutingResult.Success(cashLink.BankAccount, cashLink);
            }

            return PaymentRoutingResult.Failure(IPaymentRoutingService.MissingCashBoxMessage);
        }

        var primaryBankLink = unitOfWork.Context.Set<PropertyBankAccount>()
            .Include(a => a.BankAccount)
            .Where(a => !a.IsDeleted
                && a.ProjectId == projectId
                && a.IsActive
                && a.RoutingRole == RoutingRole.PrimaryBank
                && a.AccountType == PropertyAccountType.Bank)
            .OrderByDescending(a => a.IsDefault)
            .ThenBy(a => a.Id)
            .FirstOrDefault();

        if (primaryBankLink?.BankAccount != null
            && !primaryBankLink.BankAccount.IsDeleted
            && primaryBankLink.BankAccount.AccountType == PropertyAccountType.Bank)
        {
            return PaymentRoutingResult.Success(primaryBankLink.BankAccount, primaryBankLink);
        }

        if (project.BankAccountsId.HasValue)
        {
            var legacyAccount = unitOfWork.BankAccountRepository.Get(project.BankAccountsId.Value);
            if (legacyAccount != null
                && !legacyAccount.IsDeleted
                && legacyAccount.AccountType == PropertyAccountType.Bank)
            {
                return PaymentRoutingResult.Success(legacyAccount);
            }
        }

        return PaymentRoutingResult.Failure(IPropertyBankAccountResolver.MissingAccountMessage);
    }

    public PaymentRoutingResult ResolveForPayment(Models.Entities.Payment payment, TypeOfPayment targetMethod)
    {
        var projectId = payment.Contract?.Unit?.ProjectId;
        if (!projectId.HasValue)
        {
            projectId = unitOfWork.Context.Set<Models.Entities.Contract>()
                .AsNoTracking()
                .Where(c => c.Id == payment.ContractId)
                .Select(c => (int?)c.Unit.ProjectId)
                .FirstOrDefault();
        }

        return projectId.HasValue
            ? ResolveDestination(projectId.Value, targetMethod)
            : PaymentRoutingResult.Failure(IPropertyBankAccountResolver.MissingAccountMessage);
    }

    public async Task<PropertyRoutingPreview?> GetRoutingPreviewAsync(
        int projectId,
        CancellationToken cancellationToken = default)
    {
        var project = await unitOfWork.Context.Set<Models.Entities.Project>()
            .AsNoTracking()
            .Where(p => p.Id == projectId && !p.IsDeleted)
            .Select(p => new { p.Id, p.Name, p.BankAccountsId })
            .FirstOrDefaultAsync(cancellationToken);

        if (project == null)
            return null;

        var links = await unitOfWork.Context.Set<PropertyBankAccount>()
            .AsNoTracking()
            .Include(a => a.BankAccount)
            .Where(a => !a.IsDeleted && a.ProjectId == projectId && a.IsActive && !a.BankAccount.IsDeleted)
            .OrderByDescending(a => a.IsDefault)
            .ThenBy(a => a.Id)
            .ToListAsync(cancellationToken);

        var primaryBank = links.FirstOrDefault(a =>
            a.RoutingRole == RoutingRole.PrimaryBank
            && a.AccountType == PropertyAccountType.Bank
            && a.BankAccount.AccountType == PropertyAccountType.Bank);

        var cashBox = links.FirstOrDefault(a =>
            a.RoutingRole == RoutingRole.CashCollection
            && a.AccountType == PropertyAccountType.Cash
            && a.BankAccount.AccountType == PropertyAccountType.Cash);

        int? primaryBankId = primaryBank?.BankAccountId;
        string? primaryBankName = primaryBank?.BankAccount.AccountName;

        if (!primaryBankId.HasValue && project.BankAccountsId.HasValue)
        {
            var legacy = await unitOfWork.Context.Set<BankAccounts>()
                .AsNoTracking()
                .Where(b => b.Id == project.BankAccountsId.Value && !b.IsDeleted && b.AccountType == PropertyAccountType.Bank)
                .Select(b => new { b.Id, b.AccountName })
                .FirstOrDefaultAsync(cancellationToken);
            if (legacy != null)
            {
                primaryBankId = legacy.Id;
                primaryBankName = legacy.AccountName;
            }
        }

        return new PropertyRoutingPreview(
            project.Id,
            project.Name,
            primaryBankId,
            primaryBankName,
            cashBox?.BankAccountId,
            cashBox?.BankAccount.AccountName);
    }
}
