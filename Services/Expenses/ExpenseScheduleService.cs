using HossamFullAuth.ViewModels.SupplierContractViewModel;
using System.Data;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.Expenses;

namespace HossamFullAuth.Services.Expenses;

public sealed class ExpenseScheduleService(
    IUnitOfWork unitOfWork,
    ILogger<ExpenseScheduleService> logger) : IExpenseScheduleService
{
    public bool CreateForSupplierContract(int? supplierContractId)
    {
        if (!supplierContractId.HasValue) return false;
        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            if (!QueueForSupplierContract(supplierContractId.Value)) return false;
            unitOfWork.CommitChanges();
            transaction.Commit();
            return true;
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            logger.LogError(exception,
                "Supplier contract expense schedule rolled back for contract {SupplierContractId}",
                supplierContractId.Value);
            throw;
        }
    }

    public bool QueueForSupplierContract(int supplierContractId, IReadOnlyList<SupplierContractPaymentInput>? payments = null)
    {
        var contract = unitOfWork.SupplierContractRepository.Get(supplierContractId);
        if (contract == null || contract.IsDeleted || contract.NOOfPayment < 1) return false;

        var existing = unitOfWork.ExpensesRepository.CountActiveForContract(supplierContractId);
        if (payments != null && (existing != 0 || payments.Count != contract.NOOfPayment)) return false;
        for (var index = existing; index < contract.NOOfPayment; index++)
        {
            var expense = ExpenseScheduleMapping.CreatePendingForSupplierContract(contract.Id);
            if (payments != null)
            {
                var payment = payments[index];
                expense.Amount = payment.Amount;
                expense.DueDate = payment.DueDate.Date;
                expense.BankName = payment.BankName?.Trim();
                expense.BankAccountNumber = payment.BankAccountNumber?.Trim();
                expense.ChequeNumber = payment.ChequeNumber?.Trim();
                expense.Description = $"Supplier contract SC-{contract.Id} · Payment {index + 1}";
            }
            unitOfWork.ExpensesRepository.Add(expense);
        }
        return true;
    }

    public ExpenseScheduleOperationResult SynchronizeSupplierContractSchedule(
        int supplierContractId,
        int numberOfPayments)
    {
        if (numberOfPayments < 1)
            return ExpenseScheduleOperationResult.Failure(
                ExpenseScheduleStatus.InvalidPaymentCount,
                "The number of payments must be at least one.");
        var contract = unitOfWork.SupplierContractRepository.Get(supplierContractId);
        if (contract == null || contract.IsDeleted)
            return ExpenseScheduleOperationResult.Failure(
                ExpenseScheduleStatus.NotFound,
                "The supplier contract was not found.");

        var expenses = unitOfWork.ExpensesRepository.GetTrackedForContract(supplierContractId);
        var result = Synchronize(
            expenses,
            numberOfPayments,
            () => ExpenseScheduleMapping.CreatePendingForSupplierContract(contract.Id));
        if (!result.Succeeded) return result;

        contract.NOOfPayment = numberOfPayments;
        return ExpenseScheduleOperationResult.Success();
    }

    public bool CreateForRequest(int? requestId)
    {
        if (!requestId.HasValue) return false;
        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            if (!QueueForRequest(requestId.Value)) return false;
            unitOfWork.CommitChanges();
            transaction.Commit();
            return true;
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            logger.LogError(exception,
                "Request expense schedule rolled back for request {RequestId}", requestId.Value);
            throw;
        }
    }

    public bool QueueForRequest(int requestId)
    {
        var request = unitOfWork.RequestRepository.Get(requestId);
        if (request == null || request.IsDeleted || request.CoverageType != null || request.NOOfPayment < 0) return false;

        var rowsToCreate = request.NOOfPayment
                           - unitOfWork.ExpensesRepository.CountActiveForRequest(request.Id);
        for (var index = 0; index < rowsToCreate; index++)
            unitOfWork.ExpensesRepository.Add(ExpenseScheduleMapping.CreatePendingForRequest(request.Id));
        return true;
    }

    public void CreateSubmittedRequestSchedule(CreateRequestViewModel request)
    {
        if (unitOfWork.RequestRepository.Get(request.Id)?.CoverageType != null)
            throw new InvalidOperationException("Use the approved maintenance expense workflow.");
        if (unitOfWork.ExpensesRepository.CountActiveForRequest(request.Id) > 0) return;
        foreach (var item in request.Expenses)
        {
            unitOfWork.ExpensesRepository.Add(new Models.Entities.Expenses
            {
                Amount = item.Amount,
                Date = item.Date,
                IsDone = false,
                RequestId = request.Id,
                Description = item.Description ?? string.Empty,
                ReceiptAtt = item.ReceiptAtt ?? string.Empty,
                ApprovalAtt = item.ApprovalAtt ?? string.Empty,
                BankAccountsId = null,
                RequiresBankAccountTransaction = false
            });
        }
        unitOfWork.CommitChanges();
    }

    public ExpenseScheduleOperationResult ChangePaymentCount(
        int? id,
        ExpenseSourceType sourceType,
        int numberOfPayments)
    {
        if (!id.HasValue)
            return ExpenseScheduleOperationResult.Failure(
                ExpenseScheduleStatus.NotFound,
                "The expense source was not found.");
        if (numberOfPayments < 0)
            return ExpenseScheduleOperationResult.Failure(
                ExpenseScheduleStatus.InvalidPaymentCount,
                "The number of payments cannot be negative.");
        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            ExpenseScheduleOperationResult result;
            if (sourceType == ExpenseSourceType.SupplierContract)
            {
                result = SynchronizeSupplierContractSchedule(id.Value, numberOfPayments);
            }
            else if (sourceType == ExpenseSourceType.Request)
            {
                var request = unitOfWork.RequestRepository.Get(id.Value);
                if (request is null || request.IsDeleted)
                    return ExpenseScheduleOperationResult.Failure(
                        ExpenseScheduleStatus.NotFound,
                        "The request was not found.");
                if (request.CoverageType != null)
                    return ExpenseScheduleOperationResult.Failure(ExpenseScheduleStatus.InvalidPaymentCount,
                        "Use the approved maintenance expense; its schedule cannot add unapproved charges.");
                var expenses = unitOfWork.ExpensesRepository.GetTrackedForRequest(id.Value);
                result = Synchronize(
                    expenses,
                    numberOfPayments,
                    () => ExpenseScheduleMapping.CreatePendingForRequest(id.Value));
                if (result.Succeeded) request.NOOfPayment = numberOfPayments;
            }
            else
            {
                return ExpenseScheduleOperationResult.Failure(
                    ExpenseScheduleStatus.NotFound,
                    "The expense source type is invalid.");
            }

            if (!result.Succeeded) return result;

            unitOfWork.CommitChanges();
            transaction.Commit();
            return ExpenseScheduleOperationResult.Success();
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            logger.LogError(exception,
                "Expense schedule update rolled back for {ScheduleType} {EntityId}", sourceType, id);
            throw;
        }
    }

    private ExpenseScheduleOperationResult Synchronize(
        IReadOnlyList<Models.Entities.Expenses> expenses,
        int numberOfPayments,
        Func<Models.Entities.Expenses> createPlaceholder)
    {
        if (numberOfPayments >= expenses.Count)
        {
            for (var index = expenses.Count; index < numberOfPayments; index++)
                unitOfWork.ExpensesRepository.Add(createPlaceholder());
            return ExpenseScheduleOperationResult.Success();
        }

        var rowsToRemove = expenses.Count - numberOfPayments;
        var removable = expenses
            .Where(expense => !expense.IsDone && !IsMeaningfulPending(expense))
            .OrderByDescending(expense => expense.Id)
            .Take(rowsToRemove)
            .ToList();
        if (removable.Count != rowsToRemove)
            return ExpenseScheduleOperationResult.Failure(
                ExpenseScheduleStatus.MeaningfulPendingExpensesWouldBeLost,
                "The payment count cannot be reduced because paid or populated pending expenses would be lost.");

        unitOfWork.ExpensesRepository.RemoveRange(removable);
        return ExpenseScheduleOperationResult.Success();
    }

    private static bool IsMeaningfulPending(Models.Entities.Expenses expense) =>
        expense.Amount > 0
        || !string.IsNullOrWhiteSpace(expense.Description)
        || !string.IsNullOrWhiteSpace(expense.ReceiptAtt)
        || !string.IsNullOrWhiteSpace(expense.ApprovalAtt)
        || expense.BankAccountsId.HasValue
        || expense.Date.Date != expense.CreateDate.Date;
}
