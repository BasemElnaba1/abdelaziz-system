using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Services.Accounts;

public sealed record PaymentRoutingResult(
    bool Succeeded,
    BankAccounts? Account = null,
    PropertyBankAccount? PropertyAccount = null,
    string? Error = null)
{
    public static PaymentRoutingResult Success(BankAccounts account, PropertyBankAccount? propertyAccount = null) =>
        new(true, account, propertyAccount);

    public static PaymentRoutingResult Failure(string error) =>
        new(false, null, null, error);
}

public sealed record PropertyRoutingPreview(
    int ProjectId,
    string PropertyName,
    int? PrimaryBankAccountId,
    string? PrimaryBankAccountName,
    int? CashBoxAccountId,
    string? CashBoxAccountName)
{
    public bool HasPrimaryBank => PrimaryBankAccountId.HasValue;
    public bool HasCashBox => CashBoxAccountId.HasValue;
}

public interface IPaymentRoutingService
{
    public const string MissingCashBoxMessage =
        "No Cash Box (Cash Collection Account) is configured for this property. Assign or auto-create a Cash Box on the Property Edit page first.";

    PaymentRoutingResult ResolveDestination(int projectId, TypeOfPayment method);
    PaymentRoutingResult ResolveForPayment(Models.Entities.Payment payment, TypeOfPayment targetMethod);
    Task<PropertyRoutingPreview?> GetRoutingPreviewAsync(int projectId, CancellationToken cancellationToken = default);
}
