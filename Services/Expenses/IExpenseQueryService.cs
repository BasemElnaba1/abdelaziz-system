using HossamFullAuth.ViewModels.Expenses;

namespace HossamFullAuth.Services.Expenses;

public interface IExpenseQueryService
{
    Task<ExpenseIndexViewModel> GetIndexAsync(
        ExpenseIndexQuery query,
        CancellationToken cancellationToken = default, bool paginate = true);

    Task<ExpenseDetailsViewModel?> GetDetailsAsync(
        int expenseId,
        CancellationToken cancellationToken = default);

    Task<ExpenseAttachmentLookup?> GetAttachmentAsync(
        int expenseId,
        ExpenseAttachmentType attachmentType,
        CancellationToken cancellationToken = default);

    Task<ExpenseEditPageViewModel?> GetEditPageAsync(
        int expenseId,
        EditExpenseOperationViewModel? form = null,
        CancellationToken cancellationToken = default);

    Task<ExpensePayPageViewModel?> GetPayPageAsync(
        int expenseId,
        ClearExpenseOperationViewModel? form = null,
        CancellationToken cancellationToken = default);

    Task<ExpenseReversePaymentPageViewModel?> GetReversePaymentPageAsync(
        int expenseId,
        UnclearExpenseOperationViewModel? form = null,
        CancellationToken cancellationToken = default);
}
