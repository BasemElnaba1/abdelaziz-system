using HossamFullAuth.Models.Entities;

namespace HossamFullAuth.Services.Accounts;

public interface IPropertyBankAccountResolver
{
    public const string MissingAccountMessage =
        "This property's bank account is not configured.";

    BankAccounts? ResolveForProject(int projectId);
    BankAccounts? ResolveForPayment(Models.Entities.Payment payment);
}
