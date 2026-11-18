namespace HossamFullAuth.Services.Expenses;

public enum ExpenseScheduleStatus
{
    Succeeded,
    NotFound,
    InvalidPaymentCount,
    MeaningfulPendingExpensesWouldBeLost
}

public sealed record ExpenseScheduleOperationResult(
    ExpenseScheduleStatus Status,
    string? Error = null)
{
    public bool Succeeded => Status == ExpenseScheduleStatus.Succeeded;

    public static ExpenseScheduleOperationResult Success() =>
        new(ExpenseScheduleStatus.Succeeded);

    public static ExpenseScheduleOperationResult Failure(
        ExpenseScheduleStatus status,
        string error) => new(status, error);
}

