using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.ViewModels.Dashboard;

public readonly record struct UnitOccupancyCounts(int Total, int Occupied, int Vacant);

public sealed record DashboardRevenueCandidateRow(int PaymentId, decimal Amount);

public sealed record DashboardRecentPaymentRow(
    int PaymentId,
    string ProjectName,
    string UnitName,
    string TenantName,
    PaymentType Type,
    TypeOfPayment Method,
    State State,
    DateTime Date,
    decimal Amount,
    bool HasMethodRecord);

public sealed record DashboardExpenseAmountRow(DateTime Date, decimal Amount);

public sealed record DashboardExpenseSummaryRow(
    decimal TotalAmount,
    decimal CurrentMonthAmount,
    decimal PendingAmount,
    int RecordCount);

public sealed record DashboardRecentExpenseRow(
    int ExpenseId,
    string Description,
    string SupplierName,
    string SourceReference,
    string SourceType,
    decimal Amount,
    DateTime Date,
    bool IsDone,
    bool HasPaymentPosting,
    bool HasReversalPosting,
    string? BankAccountName);

public sealed record DashboardContractExpiryRow(
    int ContractId,
    string ProjectName,
    string UnitName,
    string TenantName,
    DateTime EndDate);

public sealed record DashboardUpcomingExpenseRow(
    int ExpenseId,
    string Description,
    string SupplierName,
    string SourceReference,
    string PropertyName,
    decimal Amount,
    DateTime DueDate,
    string? BankName,
    string? ChequeNumber);
