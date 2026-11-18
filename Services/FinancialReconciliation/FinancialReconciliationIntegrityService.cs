using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Dashboard;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.FinancialReconciliation;

public sealed class FinancialReconciliationIntegrityService
    : IFinancialReconciliationIntegrityService
{
    private readonly AppDbContext _context;
    private readonly HossamFullAuth.Services.Pagination.ListPagination? _pagination;
    private readonly IFinancialReconciliationIntegrityEvaluator _integrityEvaluator;
    private readonly ICurrentUser _currentUser;

    public FinancialReconciliationIntegrityService(
        AppDbContext context,
        IFinancialReconciliationIntegrityEvaluator integrityEvaluator,
        ICurrentUser currentUser, HossamFullAuth.Services.Pagination.ListPagination? pagination = null)
    {
        _context = context;
        _pagination = pagination;
        _integrityEvaluator = integrityEvaluator;
        _currentUser = currentUser;
    }

    public async Task<FinancialReconciliationIntegrityIndexViewModel?> GetIndexAsync(
        FinancialReconciliationIntegrityFilter filter,
        string? userName,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized()) return null;
        filter ??= new FinancialReconciliationIntegrityFilter();
        var query = _context.FinancialReconciliationExecutions.AsNoTracking()
            .Where(item => !item.IsDeleted);
        if (filter.Outcome.HasValue)
            query = query.Where(item => item.FinancialOutcome == filter.Outcome.Value);
        if (filter.ProjectId.HasValue)
            query = query.Where(item => item.Payment.Contract.Unit.ProjectId == filter.ProjectId.Value);
        if (filter.ContractId.HasValue)
            query = query.Where(item => item.Payment.ContractId == filter.ContractId.Value);
        if (filter.PaymentId.HasValue)
            query = query.Where(item => item.PaymentId == filter.PaymentId.Value);
        if (filter.ChequeId.HasValue)
            query = query.Where(item => item.ChequeId == filter.ChequeId.Value);
        if (filter.BankAccountId.HasValue)
            query = query.Where(item => item.BankAccountId == filter.BankAccountId.Value);
        if (filter.ExecutedFrom.HasValue)
            query = query.Where(item => item.ExecutedDate >= filter.ExecutedFrom.Value.Date);
        if (filter.ExecutedTo.HasValue)
        {
            var exclusiveEnd = filter.ExecutedTo.Value.Date.AddDays(1);
            query = query.Where(item => item.ExecutedDate < exclusiveEnd);
        }
        if (!string.IsNullOrWhiteSpace(filter.Executor))
        {
            var executor = filter.Executor.Trim();
            query = query.Where(item => item.ExecutedByUser.Contains(executor));
        }

        var statuses = IntegrityStatusQuery.Build(_context);
        var classified = from execution in query join status in statuses on execution.Id equals status.ExecutionId
                         select new { execution.Id, execution.ExecutedDate, status.Status };
        var counts = await classified.GroupBy(x => 1).Select(g => new
        {
            Total = g.Count(), Healthy = g.Count(x => x.Status == FinancialReconciliationIntegrityStatus.Healthy),
            Review = g.Count(x => x.Status == FinancialReconciliationIntegrityStatus.ReviewRequired),
            Critical = g.Count(x => x.Status == FinancialReconciliationIntegrityStatus.CriticalConflict)
        }).SingleOrDefaultAsync(cancellationToken);
        var summary = counts == null ? new FinancialReconciliationIntegritySummaryViewModel(0, 0, 0, 0)
            : new FinancialReconciliationIntegritySummaryViewModel(counts.Total, counts.Healthy, counts.Review, counts.Critical);
        if (filter.IntegrityStatus.HasValue) classified = classified.Where(x => x.Status == filter.IntegrityStatus.Value);
        var paged = _pagination == null ? classified : await _pagination.ApplyAsync(classified.OrderByDescending(x => x.ExecutedDate).ThenByDescending(x => x.Id), cancellationToken);
        var executionIds = await paged.OrderByDescending(x => x.ExecutedDate).ThenByDescending(x => x.Id).Select(x => x.Id).ToListAsync(cancellationToken);
        var evaluated = await _integrityEvaluator.EvaluateManyAsync(executionIds, cancellationToken);
        var filtered = executionIds.Where(evaluated.ContainsKey).Select(id => evaluated[id]).ToList();
        var rows = filtered.Select(item => new FinancialReconciliationIntegrityRowViewModel(
            item.ExecutionId,
            item.CaseId,
            item.PaymentId,
            item.ChequeId,
            item.Outcome,
            item.Amount,
            item.BankAccountId,
            item.ExecutedDate,
            item.ExecutedBy,
            item.Status,
            item.ReasonCode,
            item.BusinessMessage,
            item.EvaluatorStatus)).ToList();
        return new FinancialReconciliationIntegrityIndexViewModel(
            DashboardNavigation.CreateShell(userName, "FinancialReconciliation"),
            filter,
            summary,
            rows,
            filtered.Count == 0 ? DateTime.UtcNow : filtered.Max(item => item.CheckedAt));
    }

    public async Task<FinancialReconciliationIntegrityDetailsViewModel?> GetDetailsAsync(
        int executionId,
        string? userName,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized()) return null;
        var evaluation = await _integrityEvaluator.EvaluateAsync(executionId, cancellationToken);
        if (evaluation == null) return null;
        var item = await _context.FinancialReconciliationExecutions.AsNoTracking()
            .Include(record => record.ReconciliationCase)
                .ThenInclude(record => record.Evidence)
            .Include(record => record.BankAccount)
            .Include(record => record.Payment)
                .ThenInclude(payment => payment.Contract)
                    .ThenInclude(contract => contract.Unit)
                        .ThenInclude(unit => unit.Project)
            .SingleOrDefaultAsync(record => record.Id == executionId, cancellationToken);
        if (item == null) return null;
        var reconciliationCase = item.ReconciliationCase;
        var approved = new FinancialReconciliationIntegrityApprovedViewModel(
            reconciliationCase.Id,
            reconciliationCase.IssueType,
            reconciliationCase.ProposedDecision,
            reconciliationCase.PostingKnowledge,
            reconciliationCase.ProposedBankAccountId,
            reconciliationCase.ProposedSettlementDate,
            reconciliationCase.ProposedReturnDate,
            reconciliationCase.ProposedReturnReason,
            reconciliationCase.ApprovedByUser ?? "—",
            reconciliationCase.ApprovedDate,
            reconciliationCase.SnapshotPaymentAmount,
            reconciliationCase.SnapshotPaymentState,
            reconciliationCase.SnapshotChequeStatus,
            reconciliationCase.Evidence.OrderBy(record => record.CreateDate)
                .Select(record => new FinancialReconciliationIntegrityEvidenceViewModel(
                    record.Id,
                    record.EvidenceType,
                    record.OriginalFileName,
                    record.Notes,
                    record.CreateDate,
                    record.CreatedByUser)).ToList());
        var executed = new FinancialReconciliationIntegrityExecutedViewModel(
            item.Id,
            item.FinancialOutcome,
            item.ExecutedByUser,
            item.ExecutedDate,
            item.PaymentStateBefore,
            item.PaymentStateAfter,
            item.ChequeStatusBefore,
            item.ChequeStatusAfter,
            item.BankAccountId,
            item.BankAccount?.AccountName,
            item.Amount,
            item.BankBalanceBefore,
            item.BankBalanceAfter,
            item.SettlementJournalId,
            item.ConfirmedSettlementDate,
            item.ConfirmedReturnDate,
            item.ConfirmedReturnReason);
        var contract = item.Payment.Contract;
        return new FinancialReconciliationIntegrityDetailsViewModel(
            DashboardNavigation.CreateShell(userName, "FinancialReconciliation"),
            evaluation,
            approved,
            executed,
            contract.Id,
            contract.Unit?.ProjectId,
            contract.Unit?.Project?.Name);
    }

    private bool IsAuthorized() =>
        _currentUser.IsAuthenticated
        && !string.IsNullOrWhiteSpace(_currentUser.UserId)
        && _currentUser.IsInRole(ApplicationRoles.Admin);
}
