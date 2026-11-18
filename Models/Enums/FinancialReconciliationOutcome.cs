namespace HossamFullAuth.Models.Enums;

public enum FinancialReconciliationOutcome
{
    HistoricalCollectedAlreadyPosted = 0,
    CollectedAndPostedDuringReconciliation = 1,
    ConfirmedReturned = 2,
    PlaceholderRemovedNoCollection = 3
}
