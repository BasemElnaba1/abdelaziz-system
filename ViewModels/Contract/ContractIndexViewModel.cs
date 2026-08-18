namespace HossamFullAuth.ViewModels.Contract;

public sealed record ContractIndexViewModel(
    IReadOnlyList<CustomizeViewContractViewModel> Contracts,
    IReadOnlyList<ContractProjectOptionViewModel> Projects,
    ContractSummaryViewModel Summary);

public sealed record ContractProjectOptionViewModel(int ProjectId, string ProjectName);

public sealed record ContractSummaryViewModel(
    int Active,
    int Expiring,
    int Renewed,
    decimal ActiveValue);
