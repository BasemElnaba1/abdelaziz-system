using HossamFullAuth.ViewModels.Expenses;

namespace HossamFullAuth.Services.Expenses;

public interface IExpenseOperationsService
{
    Task<RequestExpensePageViewModel?> GetRequestExpenseAsync(int requestId, CancellationToken cancellationToken = default);
    Task<ExpenseOperationResult> RecordRequestExpenseAsync(int requestId, RecordRequestExpenseViewModel form, CancellationToken cancellationToken = default);
    ExpenseOperationResult Edit(EditExpenseOperationViewModel model);
    ExpenseOperationResult Clear(ClearExpenseOperationViewModel model);
    ExpenseOperationResult Unclear(UnclearExpenseOperationViewModel model);
}

