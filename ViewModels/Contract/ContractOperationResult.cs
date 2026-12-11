namespace HossamFullAuth.ViewModels.Contract;

public sealed class ContractOperationResult
{
    public bool Succeeded { get; init; }
    public int? ContractId { get; init; }
    public IReadOnlyList<ContractOperationError> Errors { get; init; } = [];

    public static ContractOperationResult Success(int contractId) => new()
    {
        Succeeded = true,
        ContractId = contractId
    };

    public static ContractOperationResult Failure(IEnumerable<ContractOperationError> errors) =>
        new() { Errors = errors.ToList() };

    public static ContractOperationResult Failure(string field, string message) =>
        Failure([new ContractOperationError(field, message)]);
}

public sealed record ContractOperationError(string Field, string Message);

public sealed record ContractPaymentScheduleSubmission(
    IReadOnlyList<string?> Ids,
    IReadOnlyList<string?> Dates,
    IReadOnlyList<string?> Amounts,
    IReadOnlyList<string?> Types,
    IReadOnlyList<string?> States,
    IReadOnlyList<string?> BankNames,
    IReadOnlyList<string?> ChequeNumbers,
    IReadOnlyList<string?>? ExistingPaymentIds = null,
    IReadOnlyList<string?>? ExistingPaymentVersions = null,
    IReadOnlyList<string?>? PaymentMethods = null,
    IReadOnlyList<string?>? TransferReferences = null);

public sealed record ContractCreatePreparation(
    CreateContractViewModel? Model,
    string? MissingController = null);

public enum ContractLookupMode
{
    Renewal,
    Occupied
}

public sealed record ContractLookupOptions(
    IReadOnlyList<ViewModels.Project.ViewProjectViewModel> Projects,
    IReadOnlyList<ViewModels.Unit.ViewUnitViewModel> Units,
    IReadOnlyList<ViewModels.Tenant.ViewTenantViewModel> Tenants);
