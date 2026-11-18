using System.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.Request;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.ViewModels.Expenses;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Expenses;

public sealed partial class ExpenseOperationsService(
    IUnitOfWork unitOfWork,
    IFileStorageService fileStorage,
    ILogger<ExpenseOperationsService> logger,
    IBankAccountSelectionService? bankAccountSelectionService = null,
    ICurrentUser? currentUser = null,
    HossamFullAuth.Data.AppDbContext? context = null) : IExpenseOperationsService
{
    public ExpenseOperationResult Edit(EditExpenseOperationViewModel model)
    {
        if (model.BankName?.Length > 200 || model.BankAccountNumber?.Length > 100 || model.ChequeNumber?.Length > 100
            || model.DueDate == DateTime.MinValue)
            return ExpenseOperationResult.Failure(ExpenseOperationStatus.ValidationFailed, "Enter valid payment details and due date.", model.Id);
        if (model.Notes?.Trim().Length > 2000)
            return ExpenseOperationResult.Failure(ExpenseOperationStatus.ValidationFailed, "Notes allow 2000 characters.", model.Id);
        if (model.Amount < 0)
            return ExpenseOperationResult.Failure(
                ExpenseOperationStatus.ValidationFailed,
                "The expense amount cannot be negative.",
                model.Id);
        if (model.Version == Guid.Empty)
            return MissingVersion(model.Id);

        string? newReceipt = null;
        string? newApproval = null;
        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var expense = unitOfWork.ExpensesRepository.GetIncludingDeletedForOperation(model.Id);
            var source = ResolveSource(expense, requireActiveSource: true);
            if (!source.Result.Succeeded) return source.Result;
            if (source.Request?.CoverageType != null && model.Amount != source.Request.QuotationAmount)
                return ExpenseOperationResult.Failure(ExpenseOperationStatus.ValidationFailed, "The amount must match the approved maintenance quotation.", model.Id);
            if (expense!.IsDone)
                return ExpenseOperationResult.Failure(
                    ExpenseOperationStatus.AlreadyPaid,
                    "A cleared expense must be made pending before its financial details can be edited.",
                    model.Id);
            if (HasPostingHistory(expense.Id))
                return ExpenseOperationResult.Failure(
                    ExpenseOperationStatus.ValidationFailed,
                    "This expense has immutable Bank Account posting history. Its historical financial facts are read-only.",
                    model.Id);

            unitOfWork.ExpensesRepository.SetOriginalVersion(expense, model.Version);
            newReceipt = SaveOptional(model.ReceiptAttachment);
            newApproval = SaveOptional(model.ApprovalAttachment);
            var oldReceipt = expense!.ReceiptAtt;
            var oldApproval = expense.ApprovalAtt;

            expense.Amount = model.Amount;
            expense.Date = model.Date;
            expense.Description = model.Description?.Trim() ?? string.Empty;
            expense.Notes = model.Notes?.Trim();
            expense.DueDate = model.DueDate?.Date;
            expense.BankName = model.BankName?.Trim();
            expense.BankAccountNumber = model.BankAccountNumber?.Trim();
            expense.ChequeNumber = model.ChequeNumber?.Trim();
            if (newReceipt is not null) expense.ReceiptAtt = newReceipt;
            if (newApproval is not null) expense.ApprovalAtt = newApproval;

            unitOfWork.CommitChanges();
            transaction.Commit();
            DeleteReplaced(oldReceipt, newReceipt);
            DeleteReplaced(oldApproval, newApproval);
            return ExpenseOperationResult.Success(expense.Id, source.SourceType, source.SourceId);
        }
        catch (FileValidationException exception)
        {
            transaction.Rollback();
            Cleanup(newReceipt, newApproval);
            return ExpenseOperationResult.Failure(
                ExpenseOperationStatus.ValidationFailed,
                exception.Message,
                model.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            Cleanup(newReceipt, newApproval);
            return ConcurrencyConflict(model.Id);
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            Cleanup(newReceipt, newApproval);
            logger.LogError(exception, "Expense edit rolled back for expense {ExpenseId}.", model.Id);
            throw;
        }
    }

    public ExpenseOperationResult Clear(ClearExpenseOperationViewModel model)
    {
        if (model.Version == Guid.Empty) return MissingVersion(model.Id);

        string? newReceipt = null;
        string? newApproval = null;
        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var expense = unitOfWork.ExpensesRepository.GetIncludingDeletedForOperation(model.Id);
            var source = ResolveSource(expense, requireActiveSource: true);
            if (!source.Result.Succeeded) return source.Result;
            if (expense!.IsDone)
                return ExpenseOperationResult.Failure(
                    ExpenseOperationStatus.AlreadyPaid,
                    "This expense has already been cleared.",
                    model.Id);
            if (expense.Amount <= 0)
                return ExpenseOperationResult.Failure(
                    ExpenseOperationStatus.ValidationFailed,
                    "Enter an expense amount greater than zero before clearing it.",
                    model.Id);
            if (HasPostingHistory(expense.Id))
                return ExpenseOperationResult.Failure(
                    ExpenseOperationStatus.ValidationFailed,
                    "This expense has immutable Bank Account posting history and cannot be paid again.",
                    model.Id);
            if (expense.RequiresBankAccountTransaction)
                return ExpenseOperationResult.Failure(
                    ExpenseOperationStatus.ValidationFailed,
                    "This expense already has ledger posting history and cannot be cleared again without a dedicated adjustment workflow.",
                    model.Id);

            var account = unitOfWork.BankAccountRepository.Get(model.BankAccountId);
            if (account is null
                || !(bankAccountSelectionService?.IsAllowedForProject(
                         model.BankAccountId,
                         source.ProjectId)
                     ?? unitOfWork.BankAccountRepository.IsAllowedForProject(
                         model.BankAccountId,
                         source.ProjectId)))
            {
                return ExpenseOperationResult.Failure(
                    ExpenseOperationStatus.ValidationFailed,
                    "The selected Bank Account is not authorized for this property, or Bank Account scope could not be determined. Review the property and ownership/account configuration before paying this expense.",
                    model.Id);
            }

            unitOfWork.ExpensesRepository.SetOriginalVersion(expense, model.Version);
            newReceipt = SaveOptional(model.ReceiptAttachment);
            newApproval = SaveOptional(model.ApprovalAttachment);
            var oldReceipt = expense.ReceiptAtt;
            var oldApproval = expense.ApprovalAtt;

            var balanceBefore = account.AccountValue;
            account.AccountValue -= expense.Amount;
            expense.IsDone = true;
            expense.RequiresBankAccountTransaction = true;
            expense.BankAccountsId = account.Id;
            if (newReceipt is not null) expense.ReceiptAtt = newReceipt;
            if (newApproval is not null) expense.ApprovalAtt = newApproval;
            if (source.Request is not null)
            {
                var hasOtherPending = unitOfWork.ExpensesRepository.HasOtherPendingForRequest(
                    source.Request.Id,
                    expense.Id);
                ApplyRequestPaymentState(source.Request, hasOtherPending);
            }

            var userId = currentUser?.UserId ?? expense.UpdatedByUser;
            unitOfWork.BankAccountTransactionRepository.Add(
                new BankAccountTransaction
                {
                    BankAccount = account,
                    BankAccountId = account.Id,
                    TransactionType = BankAccountTransactionType.ExpensePayment,
                    Direction = BankAccountTransactionDirection.Debit,
                    Amount = expense.Amount,
                    BalanceBefore = balanceBefore,
                    BalanceAfter = account.AccountValue,
                    TransactionDate = expense.Date,
                    Description = $"Expense #{expense.Id} payment",
                    Expense = expense,
                    ExpenseId = expense.Id,
                    CreatedByUser = userId,
                    UpdatedByUser = userId
                });

            unitOfWork.CommitChanges();
            transaction.Commit();
            DeleteReplaced(oldReceipt, newReceipt);
            DeleteReplaced(oldApproval, newApproval);
            return ExpenseOperationResult.Success(expense.Id, source.SourceType, source.SourceId);
        }
        catch (FileValidationException exception)
        {
            transaction.Rollback();
            Cleanup(newReceipt, newApproval);
            return ExpenseOperationResult.Failure(
                ExpenseOperationStatus.ValidationFailed,
                exception.Message,
                model.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            Cleanup(newReceipt, newApproval);
            return ConcurrencyConflict(model.Id);
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            Cleanup(newReceipt, newApproval);
            logger.LogError(exception, "Expense clearing rolled back for expense {ExpenseId}.", model.Id);
            throw;
        }
    }

    public ExpenseOperationResult Unclear(UnclearExpenseOperationViewModel model)
    {
        if (model.Version == Guid.Empty) return MissingVersion(model.Id);

        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var expense = unitOfWork.ExpensesRepository.GetIncludingDeletedForOperation(model.Id);
            var source = ResolveSource(expense, requireActiveSource: false);
            if (!source.Result.Succeeded) return source.Result;
            if (!expense!.IsDone)
                return ExpenseOperationResult.Failure(
                    ExpenseOperationStatus.AlreadyPending,
                    "This expense is already pending.",
                    model.Id);
            if (!expense.BankAccountsId.HasValue)
                return ExpenseOperationResult.Failure(
                    ExpenseOperationStatus.ValidationFailed,
                    "The bank account used to clear this expense is unavailable.",
                    model.Id);

            var account = unitOfWork.BankAccountRepository.GetIncludingDeleted(expense.BankAccountsId.Value);
            if (account is null)
                return ExpenseOperationResult.Failure(
                    ExpenseOperationStatus.ValidationFailed,
                    "The bank account used to clear this expense no longer exists.",
                    model.Id);

            if (!unitOfWork.BankAccountTransactionRepository.Exists(
                    BankAccountTransactionType.ExpensePayment, expense.Id))
                return ExpenseOperationResult.Failure(
                    ExpenseOperationStatus.ValidationFailed,
                    "This historical expense does not have confirmed bank posting evidence and requires financial review before reversal.",
                    model.Id);
            if (unitOfWork.BankAccountTransactionRepository.Exists(
                    BankAccountTransactionType.ExpenseReversal, expense.Id))
                return ExpenseOperationResult.Failure(
                    ExpenseOperationStatus.AlreadyPending,
                    "This expense reversal has already been posted.",
                    model.Id);

            unitOfWork.ExpensesRepository.SetOriginalVersion(expense, model.Version);
            var balanceBefore = account.AccountValue;
            account.AccountValue += expense.Amount;
            expense.IsDone = false;
            expense.RequiresBankAccountTransaction = true;
            expense.BankAccountsId = null;
            if (source.Request is not null && !source.Request.IsDeleted)
                ApplyRequestPaymentState(source.Request, hasUnpaidExpenses: true);

            var userId = currentUser?.UserId ?? expense.UpdatedByUser;
            unitOfWork.BankAccountTransactionRepository.Add(
                new BankAccountTransaction
                {
                    BankAccount = account,
                    BankAccountId = account.Id,
                    TransactionType = BankAccountTransactionType.ExpenseReversal,
                    Direction = BankAccountTransactionDirection.Credit,
                    Amount = expense.Amount,
                    BalanceBefore = balanceBefore,
                    BalanceAfter = account.AccountValue,
                    TransactionDate = DateTime.UtcNow,
                    Description = $"Expense #{expense.Id} reversal",
                    Expense = expense,
                    ExpenseId = expense.Id,
                    CreatedByUser = userId,
                    UpdatedByUser = userId
                });

            unitOfWork.CommitChanges();
            transaction.Commit();
            return ExpenseOperationResult.Success(expense.Id, source.SourceType, source.SourceId);
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return ConcurrencyConflict(model.Id);
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            logger.LogError(exception, "Expense unclear rolled back for expense {ExpenseId}.", model.Id);
            throw;
        }
    }

    private static void ApplyRequestPaymentState(
        Models.Entities.Request request,
        bool hasUnpaidExpenses)
    {
        if (request.CoverageType != null) return;
        var previousState = request.State;
        if (!hasUnpaidExpenses)
        {
            if (request.State == StateOfRequest.CompletedNotPaid)
                request.State = StateOfRequest.completed;
            else if (request.State == StateOfRequest.inprogress)
                request.State = StateOfRequest.PaidNotCompleted;
        }
        else if (request.State == StateOfRequest.PaidNotCompleted)
        {
            request.State = StateOfRequest.inprogress;
        }
        else if (request.State == StateOfRequest.completed)
        {
            request.State = StateOfRequest.CompletedNotPaid;
        }
        RequestCompletionTracking.ApplyTransition(request, previousState, DateTime.Now);
    }

    private static SourceResolution ResolveSource(
        Models.Entities.Expenses? expense,
        bool requireActiveSource)
    {
        if (expense is null)
            return SourceResolution.Failure(ExpenseOperationStatus.NotFound, "The expense was not found.");
        if (expense.IsDeleted)
            return SourceResolution.Failure(ExpenseOperationStatus.NotFound, "The expense has been deleted.", expense.Id);

        var hasRequest = expense.RequestId.HasValue && expense.Request is not null;
        var hasContract = expense.SupplierContractId.HasValue && expense.SupplierContract is not null;
        if (hasRequest == hasContract)
            return SourceResolution.Failure(
                ExpenseOperationStatus.ValidationFailed,
                "The expense source is invalid.",
                expense.Id);

        if (hasRequest)
        {
            if (requireActiveSource && expense.Request!.IsDeleted)
                return SourceResolution.Failure(
                    ExpenseOperationStatus.ValidationFailed,
                    "The related request has been deleted.",
                    expense.Id);
            if (!expense.Request!.ProjectId.HasValue)
                return SourceResolution.Failure(
                    ExpenseOperationStatus.ValidationFailed,
                    "The related request does not identify a property.",
                    expense.Id);
            return SourceResolution.Success(
                ExpenseSourceType.Request,
                expense.Request.Id,
                expense.Request.ProjectId.Value,
                expense.Request);
        }

        if (requireActiveSource && expense.SupplierContract!.IsDeleted)
            return SourceResolution.Failure(
                ExpenseOperationStatus.ValidationFailed,
                "The related supplier contract has been deleted.",
                expense.Id);
        return SourceResolution.Success(
            ExpenseSourceType.SupplierContract,
            expense.SupplierContract!.Id,
            expense.SupplierContract.ProjectId);
    }

    private string? SaveOptional(IFormFile? attachment) =>
        attachment is null ? null : fileStorage.Save(attachment, "expenses");

    private bool HasPostingHistory(int expenseId) =>
        unitOfWork.BankAccountTransactionRepository.Exists(
            BankAccountTransactionType.ExpensePayment,
            expenseId)
        || unitOfWork.BankAccountTransactionRepository.Exists(
            BankAccountTransactionType.ExpenseReversal,
            expenseId);

    private void DeleteReplaced(string existingKey, string? replacementKey)
    {
        if (replacementKey is not null && !string.IsNullOrWhiteSpace(existingKey))
            fileStorage.Delete(existingKey);
    }

    private void Cleanup(params string?[] keys)
    {
        foreach (var key in keys.Where(key => !string.IsNullOrWhiteSpace(key)))
            fileStorage.Delete(key!);
    }

    private static ExpenseOperationResult MissingVersion(int expenseId) =>
        ExpenseOperationResult.Failure(
            ExpenseOperationStatus.ValidationFailed,
            "Reload the expense before saving changes.",
            expenseId);

    private static ExpenseOperationResult ConcurrencyConflict(int expenseId) =>
        ExpenseOperationResult.Failure(
            ExpenseOperationStatus.ConcurrencyConflict,
            "This expense was changed by another user. Refresh the page and review the latest information before trying again.",
            expenseId);

    private sealed record SourceResolution(
        ExpenseOperationResult Result,
        ExpenseSourceType SourceType = default,
        int SourceId = 0,
        int ProjectId = 0,
        Models.Entities.Request? Request = null)
    {
        public static SourceResolution Success(
            ExpenseSourceType sourceType,
            int sourceId,
            int projectId,
            Models.Entities.Request? request = null) => new(
            ExpenseOperationResult.Success(0, sourceType, sourceId),
            sourceType,
            sourceId,
            projectId,
            request);

        public static SourceResolution Failure(
            ExpenseOperationStatus status,
            string error,
            int? expenseId = null) => new(ExpenseOperationResult.Failure(status, error, expenseId));
    }
}
