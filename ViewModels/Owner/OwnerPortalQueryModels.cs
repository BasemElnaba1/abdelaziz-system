namespace HossamFullAuth.ViewModels.Owner;

public sealed record OwnerPortalHeaderQueryModel(string OwnerName, string PortalEmail);

public sealed record OwnerPortalProjectQueryModel(
    int ProjectId,
    string Name,
    string Reference,
    string Address,
    Models.Enums.Emirate Location,
    decimal OwnershipPercentage,
    int TotalUnits,
    int OccupiedUnits,
    int VacantUnits);

public sealed record OwnerPortalSummaryQueryModel(
    int ReturnedCheques,
    int ExpiredContracts);

public sealed record OwnerIncomePaymentQueryRow(
    int PaymentId,
    int ProjectId,
    string ProjectName,
    string UnitName,
    string TenantName,
    DateTime Date,
    decimal Amount,
    decimal OwnershipPercentage);
