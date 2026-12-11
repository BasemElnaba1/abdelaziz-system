using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Services.Accounts;

public interface IPropertyBankAccountResolver
{
    public const string MissingAccountMessage =
        "This property's bank account is not configured.";

    BankAccounts? ResolveForProject(int projectId);
    BankAccounts? ResolveForPayment(Models.Entities.Payment payment);
    IReadOnlyList<PropertyBankAccount> GetActiveAccountsForProject(int projectId, PropertyAccountType? accountType = null);
    PropertyBankAccount? GetDefaultPropertyAccountForProject(int projectId);
    PropertyBankAccount? GetDefaultCashAccountForProject(int projectId);
}
