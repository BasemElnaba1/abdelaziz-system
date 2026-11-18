namespace HossamFullAuth.ViewModels.Expenses;

public enum ExpenseReportingStatus
{
    Pending,
    Paid,
    PaymentReversed,
    RequiresReview
}

public static class ExpenseReportingPresentation
{
    public static ExpenseReportingStatus Resolve(
        bool isDone,
        bool hasPaymentPosting,
        bool hasReversalPosting)
    {
        if (hasReversalPosting) return ExpenseReportingStatus.PaymentReversed;
        if (hasPaymentPosting) return ExpenseReportingStatus.Paid;
        return isDone ? ExpenseReportingStatus.RequiresReview : ExpenseReportingStatus.Pending;
    }

    public static string Label(ExpenseReportingStatus status) => status switch
    {
        ExpenseReportingStatus.Paid => "Paid",
        ExpenseReportingStatus.PaymentReversed => "Payment Reversed",
        ExpenseReportingStatus.RequiresReview => "Requires Review",
        _ => "Pending"
    };

    public static string BadgeVariant(ExpenseReportingStatus status) => status switch
    {
        ExpenseReportingStatus.Paid => "green",
        ExpenseReportingStatus.Pending => "amber",
        _ => "gray"
    };
}
