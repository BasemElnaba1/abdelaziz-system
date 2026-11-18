using System.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.Request;
using HossamFullAuth.ViewModels.Expenses;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Expenses;

public sealed partial class ExpenseOperationsService
{
    private bool CanManageRequestExpense => currentUser is { IsAuthenticated: true }
        && (currentUser.IsInRole(ApplicationRoles.Admin) || currentUser.IsInRole(ApplicationRoles.Employee));

    public async Task<RequestExpensePageViewModel?> GetRequestExpenseAsync(int requestId, CancellationToken cancellationToken = default)
    {
        if (!CanManageRequestExpense || context == null) return null;
        var request = await context.Requests.AsNoTracking().Include(r => r.Project).Include(r => r.Unit)
            .Include(r => r.Tenant).Include(r => r.Supplier).Include(r => r.TypeOfService)
            .SingleOrDefaultAsync(r => r.Id == requestId && !r.IsDeleted, cancellationToken);
        if (request == null) return null;
        var submission = await context.SupplierJobEntries.AsNoTracking()
            .Where(e => e.RequestId == requestId && e.SupplierId == request.SupplierId && (e.IsVerificationSubmission || e.Completed))
            .OrderByDescending(e => e.Id).FirstOrDefaultAsync(cancellationToken);
        var expenses = await context.Expenses.AsNoTracking().Where(e => e.RequestId == requestId && !e.IsDeleted)
            .OrderBy(e => e.Date).ThenBy(e => e.Id)
            .Select(e => new RequestExpenseHistoryItem(e.Id, e.Amount, e.Date, e.IsDone,
                context.BankAccountTransactions.Any(p => p.ExpenseId == e.Id && p.TransactionType == BankAccountTransactionType.ExpensePayment),
                context.BankAccountTransactions.Any(p => p.ExpenseId == e.Id && p.TransactionType == BankAccountTransactionType.ExpenseReversal),
                context.BankAccountTransactions.Where(p => p.ExpenseId == e.Id && p.TransactionType == BankAccountTransactionType.ExpensePayment)
                    .Select(p => (DateTime?)p.TransactionDate).FirstOrDefault()))
            .ToListAsync(cancellationToken);
        var reason = RequestExpenseGuard(request, submission);
        return new RequestExpensePageViewModel
        {
            RequestId = request.Id, Reference = request.UniqueColm,
            PropertyName = request.Project?.Name ?? "Unavailable", UnitName = request.Unit?.Name ?? "Whole property",
            TenantName = request.Tenant == null ? "Not recorded" : request.Tenant.FirstName + " " + request.Tenant.LastName,
            SupplierName = request.Supplier?.Name ?? "Unassigned", ServiceName = request.TypeOfService.Name,
            SupplierContractId = request.AssignedSupplierContractId, Submission = submission, Expenses = expenses,
            CanRecord = reason == null && expenses.Count == 0,
            UnavailableReason = expenses.Count > 0 ? "Use the existing expense records and payment schedule." : reason,
            Form = new() { Version = request.Version, Amount = request.QuotationAmount ?? submission?.Cost ?? 0,
                Description = request.UniqueColm + " · " + request.TypeOfService.Name }
        };
    }

    private string? RequestExpenseGuard(Models.Entities.Request request, Models.Entities.SupplierJobEntry? submission)
    {
        if (request.CoverageType != null && (request.CoverageType != CoverageType.OwnerExtraCharge || request.CostApprovedAt == null))
            return "Only approved owner extra charges can create request expenses.";
        if (request.CreatedByUser == currentUser?.UserId) return "You cannot record an expense for your own request.";
        if (request.Project == null || request.Project.IsDeleted || request.Unit is { IsDeleted: true }
            || (request.Unit != null && request.Unit.ProjectId != request.ProjectId))
            return "The request property or unit is unavailable.";
        if (request.SupplierId == null || request.Supplier == null) return "The request must have an assigned supplier.";
        var lifecycle = RequestLifecycle.Resolve(request);
        if (lifecycle != RequestLifecycleStatus.AwaitingVerification && lifecycle != RequestLifecycleStatus.Completed)
            return "Record the expense after work completion.";
        if (submission == null || string.IsNullOrWhiteSpace(submission.ActionsTaken)
            || string.IsNullOrWhiteSpace(submission.PhotoKey))
            return "Supplier completion evidence with a caption and photo is required.";
        return null;
    }

    public async Task<ExpenseOperationResult> RecordRequestExpenseAsync(int requestId, RecordRequestExpenseViewModel form, CancellationToken cancellationToken = default)
    {
        ExpenseOperationResult Invalid(string error) => ExpenseOperationResult.Failure(ExpenseOperationStatus.ValidationFailed, error);
        if (!CanManageRequestExpense || context == null)
            return ExpenseOperationResult.Failure(ExpenseOperationStatus.NotFound, "Request not found.");
        if (form.Version == Guid.Empty) return Invalid("Reload the request before recording an expense.");
        var description = form.Description?.Trim();
        var notes = form.Notes?.Trim();
        if (string.IsNullOrWhiteSpace(description) || description.Length > 2000 || notes?.Length > 2000
            || form.Amount < 0 || form.Amount > 999999999.99m || decimal.Round(form.Amount, 2) != form.Amount
            || form.Date == default)
            return Invalid("Enter a description, valid date and non-negative amount with at most two decimal places. Description and notes allow 2000 characters.");
        string? receipt = null;
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            var request = await context.Requests.Include(r => r.Project).Include(r => r.Unit).Include(r => r.Supplier)
                .SingleOrDefaultAsync(r => r.Id == requestId && !r.IsDeleted, cancellationToken);
            if (request == null) return ExpenseOperationResult.Failure(ExpenseOperationStatus.NotFound, "Request not found.");
            if (request.Version != form.Version) return ConcurrencyConflict(0);
            var submission = await context.SupplierJobEntries.AsNoTracking()
                .Where(e => e.RequestId == requestId && e.SupplierId == request.SupplierId && (e.IsVerificationSubmission || e.Completed))
                .OrderByDescending(e => e.Id).FirstOrDefaultAsync(cancellationToken);
            var reason = RequestExpenseGuard(request, submission);
            if (request.CoverageType != null && form.Amount != request.QuotationAmount) return Invalid("Expense must equal the approved quotation.");
            if (reason != null) return Invalid(reason);
            if (await context.Expenses.AnyAsync(e => e.RequestId == requestId && !e.IsDeleted, cancellationToken))
                return Invalid("This request already has expenses. Use its existing expense records and payment schedule.");
            context.Entry(request).Property(r => r.Version).OriginalValue = form.Version;
            context.Entry(request).Property(r => r.Version).IsModified = true;
            // Never infer a legacy tenant from the unit's current occupancy.
            receipt = SaveOptional(form.ReceiptAttachment);
            var expense = new Models.Entities.Expenses
            {
                RequestId = request.Id, SupplierContractId = null, Amount = form.Amount, Date = form.Date.Date,
                Description = description, Notes = notes, ReceiptAtt = receipt ?? "", ApprovalAtt = "",
                IsDone = false, RequiresBankAccountTransaction = false, BankAccountsId = null
            };
            context.Expenses.Add(expense);
            request.NOOfPayment = Math.Max(1, request.NOOfPayment);
            var previous = request.State;
            if (request.CoverageType == null && request.State == StateOfRequest.completed) request.State = StateOfRequest.CompletedNotPaid;
            else if (request.State == StateOfRequest.PaidNotCompleted) request.State = StateOfRequest.inprogress;
            RequestCompletionTracking.ApplyTransition(request, previous, DateTime.Now);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ExpenseOperationResult.Success(expense.Id, ExpenseSourceType.Request, request.Id);
        }
        catch (FileValidationException exception)
        {
            await transaction.RollbackAsync(cancellationToken); Cleanup(receipt); context.ChangeTracker.Clear();
            return Invalid(exception.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken); Cleanup(receipt); context.ChangeTracker.Clear();
            return ConcurrencyConflict(0);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken); Cleanup(receipt); context.ChangeTracker.Clear(); throw;
        }
    }
}
