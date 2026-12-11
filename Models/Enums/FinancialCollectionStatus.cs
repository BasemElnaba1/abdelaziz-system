namespace HossamFullAuth.Models.Enums;

/// <summary>
/// Read-only financial interpretation of a Payment. This value is derived and is
/// never persisted.
/// </summary>
public enum FinancialCollectionStatus
{
    Outstanding,
    AwaitingChequeClearance,
    Collected,
    Returned,
    ReviewRequired,
    FrozenLegal,
    BadDebt,
    Voided
}
