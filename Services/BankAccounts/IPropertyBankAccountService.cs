using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Report;

namespace HossamFullAuth.Services.Accounts;

public sealed record PropertyBankAccountOperationResult(bool Succeeded, int? Id = null, string? Error = null)
{
    public static PropertyBankAccountOperationResult Success(int id) => new(true, id);
    public static PropertyBankAccountOperationResult Failure(string error) => new(false, null, error);
}

public interface IPropertyBankAccountService
{
    Task<IReadOnlyList<PropertyBankAccount>> GetAccountsForProjectAsync(
        int projectId,
        CancellationToken cancellationToken = default);

    Task<PropertyAccountsReportViewModel> GetAccountsReportAsync(
        int? projectId = null,
        PropertyAccountType? accountType = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken cancellationToken = default);

    Task<PropertyBankAccountOperationResult> AddAccountAsync(
        int projectId,
        string bankName,
        string accountName,
        string accountNumberOrIban,
        string branch,
        bool isDefault,
        decimal openingBalance = 0m,
        PropertyAccountType accountType = PropertyAccountType.Bank,
        CancellationToken cancellationToken = default);

    Task<PropertyBankAccountOperationResult> SetDefaultAsync(
        int projectId,
        int propertyBankAccountId,
        CancellationToken cancellationToken = default);

    Task<PropertyBankAccountOperationResult> SetActiveAsync(
        int projectId,
        int propertyBankAccountId,
        bool isActive,
        CancellationToken cancellationToken = default);
}
