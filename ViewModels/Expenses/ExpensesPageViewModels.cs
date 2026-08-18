using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.Supplier;

namespace HossamFullAuth.ViewModels.Expenses;

public sealed record ExpenseLookupOptions(
    IReadOnlyList<ViewAccountViewModel> Accounts,
    IReadOnlyList<ViewProjectViewModel> Projects,
    IReadOnlyList<ViewSupplierViewModel> Suppliers);

public sealed record ExpenseLinesViewModel(
    IReadOnlyList<ViewExpensesViewModel> Expenses,
    IReadOnlyList<ViewAccountViewModel> Accounts);

public sealed record ExpensesReportResult(
    IReadOnlyList<ViewExpensesReportViewModel> Items,
    decimal Total,
    bool IsUnitReport,
    decimal UnitShareFromProjectExpenses,
    decimal TotalIncludingProjectExpenses);

public sealed record DebitsReportResult(
    IReadOnlyList<ViewDebtsReportViewModel> Items,
    decimal Total);
