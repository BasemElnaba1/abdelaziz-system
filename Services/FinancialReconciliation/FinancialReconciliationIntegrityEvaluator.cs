using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Payment;
using Microsoft.EntityFrameworkCore;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Services.FinancialReconciliation;

/// <summary>
/// Re-evaluates durable reconciliation evidence without changing persisted data.
/// Every query is no-tracking and this service never calls SaveChanges.
/// </summary>
public sealed class FinancialReconciliationIntegrityEvaluator
    : IFinancialReconciliationIntegrityEvaluator
{
    private readonly AppDbContext _context;
    private readonly IPaymentFinancialCollectionEvaluator _financialEvaluator;

    public FinancialReconciliationIntegrityEvaluator(
        AppDbContext context,
        IPaymentFinancialCollectionEvaluator financialEvaluator)
    {
        _context = context;
        _financialEvaluator = financialEvaluator;
    }

    public async Task<FinancialReconciliationIntegrityResult?> EvaluateAsync(
        int executionId,
        CancellationToken cancellationToken = default)
    {
        var results = await EvaluateManyAsync([executionId], cancellationToken);
        return results.GetValueOrDefault(executionId);
    }

    public async Task<IReadOnlyDictionary<int, FinancialReconciliationIntegrityResult>> EvaluateManyAsync(
        IReadOnlyCollection<int> executionIds,
        CancellationToken cancellationToken = default)
    {
        if (executionIds.Count == 0)
            return new Dictionary<int, FinancialReconciliationIntegrityResult>();

        var requestedIds = executionIds.Distinct().ToArray();
        var requested = await _context.FinancialReconciliationExecutions.AsNoTracking()
            .Where(item => requestedIds.Contains(item.Id))
            .ToListAsync(cancellationToken);
        if (requested.Count == 0)
            return new Dictionary<int, FinancialReconciliationIntegrityResult>();

        var caseIds = requested.Select(item => item.FinancialReconciliationCaseId).Distinct().ToArray();
        var paymentIds = requested.Select(item => item.PaymentId).Distinct().ToArray();
        var executionChequeIds = requested.Where(item => item.ChequeId.HasValue)
            .Select(item => item.ChequeId!.Value).Distinct().ToArray();
        var executionJournalIds = requested.Where(item => item.SettlementJournalId.HasValue)
            .Select(item => item.SettlementJournalId!.Value).Distinct().ToArray();
        var accountIds = requested.Where(item => item.BankAccountId.HasValue)
            .Select(item => item.BankAccountId!.Value).Distinct().ToArray();

        var cases = await _context.FinancialReconciliationCases.AsNoTracking()
            .Where(item => caseIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var payments = await _context.Payments.AsNoTracking()
            .Include(item => item.Chqeue)
            .Where(item => paymentIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var originalCheques = executionChequeIds.Length == 0
            ? new Dictionary<int, Cheque>()
            : await _context.Cheques.AsNoTracking()
                .Where(item => executionChequeIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, cancellationToken);
        var accounts = accountIds.Length == 0
            ? new Dictionary<int, BankAccounts>()
            : await _context.BankAccounts.AsNoTracking()
                .Where(item => accountIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, cancellationToken);

        var journals = await _context.ChequeSettlementJournals.AsNoTracking()
            .Where(item => paymentIds.Contains(item.PaymentId)
                           || executionChequeIds.Contains(item.ChequeId)
                           || executionJournalIds.Contains(item.Id))
            .ToListAsync(cancellationToken);
        var evidence = await _context.FinancialReconciliationEvidence.AsNoTracking()
            .Where(item => caseIds.Contains(item.ReconciliationCaseId))
            .ToListAsync(cancellationToken);
        var relatedExecutions = await _context.FinancialReconciliationExecutions.AsNoTracking()
            .Include(item => item.ReconciliationCase)
            .Where(item => caseIds.Contains(item.FinancialReconciliationCaseId)
                           || paymentIds.Contains(item.PaymentId))
            .ToListAsync(cancellationToken);
        var ledgerTransactions = await _context.BankAccountTransactions.AsNoTracking()
            .Where(transaction => transaction.FinancialReconciliationExecutionId.HasValue
                                  && requestedIds.Contains(transaction.FinancialReconciliationExecutionId.Value)
                                  || transaction.ChequeSettlementJournalId.HasValue
                                  && executionJournalIds.Contains(transaction.ChequeSettlementJournalId.Value)
                                  || transaction.PaymentId.HasValue
                                  && paymentIds.Contains(transaction.PaymentId.Value))
            .ToListAsync(cancellationToken);

        var checkedAt = DateTime.UtcNow;
        return requested.ToDictionary(
            item => item.Id,
            item => EvaluateLoaded(
                item,
                cases.GetValueOrDefault(item.FinancialReconciliationCaseId),
                payments.GetValueOrDefault(item.PaymentId),
                item.ChequeId.HasValue ? originalCheques.GetValueOrDefault(item.ChequeId.Value) : null,
                item.BankAccountId.HasValue ? accounts.GetValueOrDefault(item.BankAccountId.Value) : null,
                journals.Where(journal => journal.PaymentId == item.PaymentId
                                          || item.ChequeId.HasValue && journal.ChequeId == item.ChequeId.Value
                                          || item.SettlementJournalId == journal.Id).ToList(),
                evidence.Where(record => record.ReconciliationCaseId == item.FinancialReconciliationCaseId)
                    .ToList(),
                relatedExecutions.Where(execution =>
                    execution.FinancialReconciliationCaseId == item.FinancialReconciliationCaseId
                    || execution.PaymentId == item.PaymentId).ToList(),
                ledgerTransactions.Where(transaction =>
                    transaction.FinancialReconciliationExecutionId == item.Id
                    || item.SettlementJournalId.HasValue
                    && transaction.ChequeSettlementJournalId == item.SettlementJournalId
                    || transaction.PaymentId == item.PaymentId).ToList(),
                checkedAt));
    }

    private FinancialReconciliationIntegrityResult EvaluateLoaded(
        FinancialReconciliationExecution execution,
        FinancialReconciliationCase? reconciliationCase,
        PaymentEntity? payment,
        Cheque? originalCheque,
        BankAccounts? historicalAccount,
        IReadOnlyList<ChequeSettlementJournal> journals,
        IReadOnlyList<FinancialReconciliationEvidence> evidence,
        IReadOnlyList<FinancialReconciliationExecution> relatedExecutions,
        IReadOnlyList<BankAccountTransaction> ledgerTransactions,
        DateTime checkedAt)
    {
        var issues = new List<FinancialReconciliationIntegrityIssue>();
        void Add(
            FinancialReconciliationIntegrityReasonCode code,
            FinancialReconciliationIntegrityStatus status,
            string message)
        {
            if (issues.All(issue => issue.ReasonCode != code))
                issues.Add(new FinancialReconciliationIntegrityIssue(code, status, message));
        }

        var caseExecutions = relatedExecutions
            .Where(item => item.FinancialReconciliationCaseId == execution.FinancialReconciliationCaseId)
            .ToList();
        if (caseExecutions.Count != 1)
            Add(FinancialReconciliationIntegrityReasonCode.ExecutionDuplicate,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The reconciliation Case has duplicate or missing execution evidence.");
        if (execution.IsDeleted)
            Add(FinancialReconciliationIntegrityReasonCode.ExecutionSnapshotMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The append-only execution has been marked deleted.");

        if (reconciliationCase == null || reconciliationCase.IsDeleted)
        {
            Add(FinancialReconciliationIntegrityReasonCode.CaseMissing,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The execution no longer has its preserved reconciliation Case.");
        }
        else
        {
            ValidateCase(execution, reconciliationCase, Add);
        }

        if (execution.FinancialOutcome is
                FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted
                or FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation
            && (!execution.BankAccountId.HasValue || historicalAccount == null))
            Add(FinancialReconciliationIntegrityReasonCode.BankAccountMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The historical Bank Account referenced by the execution is missing.");

        if (payment == null || payment.IsDeleted)
        {
            Add(FinancialReconciliationIntegrityReasonCode.PaymentMissing,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The Payment referenced by this execution is missing or deleted.");
        }
        else
        {
            if (payment.WorkflowGeneration.HasValue)
                Add(FinancialReconciliationIntegrityReasonCode.WorkflowProvenanceMismatch,
                    FinancialReconciliationIntegrityStatus.CriticalConflict,
                    "A legacy reconciliation Payment no longer has NULL workflow provenance.");
            if (payment.Amount != execution.Amount
                || reconciliationCase != null && reconciliationCase.SnapshotPaymentAmount != execution.Amount)
                Add(FinancialReconciliationIntegrityReasonCode.AmountMismatch,
                    FinancialReconciliationIntegrityStatus.CriticalConflict,
                    "Execution, approved snapshot, and current Payment amounts do not agree.");
        }

        var relevantJournals = journals.Where(item => !item.IsDeleted).ToList();
        var allJournalEvidence = journals.ToList();
        switch (execution.FinancialOutcome)
        {
            case FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted:
                ValidateHistoricalAlreadyPosted(
                    execution, reconciliationCase, payment, originalCheque,
                    allJournalEvidence, evidence, Add);
                break;
            case FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation:
                ValidatePostedDuringReconciliation(
                    execution, reconciliationCase, payment, originalCheque,
                    allJournalEvidence, evidence, Add);
                break;
            case FinancialReconciliationOutcome.ConfirmedReturned:
                ValidateReturned(
                    execution, reconciliationCase, payment, originalCheque,
                    allJournalEvidence, evidence, Add);
                break;
            case FinancialReconciliationOutcome.PlaceholderRemovedNoCollection:
                ValidatePlaceholder(
                    execution, reconciliationCase, payment, originalCheque,
                    allJournalEvidence, Add);
                break;
            default:
                Add(FinancialReconciliationIntegrityReasonCode.UnknownConflict,
                    FinancialReconciliationIntegrityStatus.CriticalConflict,
                    "The execution outcome is not recognized.");
                break;
        }
        ValidateLedger(execution, allJournalEvidence, ledgerTransactions, Add);

        FinancialCollectionEvaluation? evaluation = null;
        if (payment != null)
        {
            var evaluatorExecutions = relatedExecutions
                .Where(item => item.PaymentId == payment.Id).ToList();
            evaluation = _financialEvaluator.Evaluate(new PaymentFinancialCollectionEvidence(
                payment,
                relevantJournals,
                0,
                0,
                0,
                evaluatorExecutions,
                ledgerTransactions));
            if (issues.Count == 0)
            {
                var expected = ExpectedFinancialStatus(execution.FinancialOutcome);
                if (evaluation.Status != expected)
                    Add(FinancialReconciliationIntegrityReasonCode.EvaluatorMismatch,
                        FinancialReconciliationIntegrityStatus.CriticalConflict,
                        $"Integrity evidence expects {expected}, but the centralized evaluator reports {evaluation.Status}.");
            }
        }

        issues = issues
            .OrderByDescending(issue => issue.Status)
            .ThenBy(issue => issue.ReasonCode)
            .ToList();
        var status = issues.Count == 0
            ? FinancialReconciliationIntegrityStatus.Healthy
            : issues.Max(issue => issue.Status);
        var currentCheque = payment?.Chqeue;
        var expectedSummary = ExpectedSummary(execution.FinancialOutcome);
        var actualSummary = payment == null
            ? "Payment missing"
            : $"Payment {payment.State}; Cheque {(currentCheque == null ? "unlinked" : currentCheque.Status.ToString())}; " +
              $"{relevantJournals.Count} active settlement journal(s); evaluator {evaluation?.Status.ToString() ?? "unavailable"}";
        var current = new FinancialReconciliationIntegrityCurrentState(
            payment?.State,
            payment?.TypeOfPayment,
            payment?.WorkflowGeneration,
            payment?.ChqeueId,
            currentCheque?.Status,
            currentCheque?.DateOfCollect,
            currentCheque?.ReturnedDate,
            currentCheque?.ReturnReason ?? string.Empty,
            currentCheque?.BankAccountsId,
            relevantJournals.Count,
            evaluation?.Status,
            evaluation?.ReasonCode ?? string.Empty,
            evaluation?.Reason ?? string.Empty);

        return new FinancialReconciliationIntegrityResult(
            status,
            issues,
            execution.Id,
            execution.FinancialReconciliationCaseId,
            execution.PaymentId,
            execution.ChequeId,
            execution.BankAccountId,
            execution.SettlementJournalId,
            execution.Decision,
            execution.FinancialOutcome,
            execution.Amount,
            execution.ExecutedDate,
            execution.ExecutedByUser,
            evaluation?.Status,
            expectedSummary,
            actualSummary,
            current,
            checkedAt);
    }

    private static void ValidateLedger(
        FinancialReconciliationExecution execution,
        IReadOnlyList<ChequeSettlementJournal> journals,
        IReadOnlyList<BankAccountTransaction> transactions,
        Action<FinancialReconciliationIntegrityReasonCode, FinancialReconciliationIntegrityStatus, string> add)
    {
        var linked = transactions.Where(transaction =>
                transaction.FinancialReconciliationExecutionId == execution.Id
                || execution.SettlementJournalId.HasValue
                && transaction.ChequeSettlementJournalId == execution.SettlementJournalId)
            .ToList();
        if (execution.FinancialOutcome != FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation)
        {
            if (linked.Count > 0)
                add(FinancialReconciliationIntegrityReasonCode.BankAccountLedgerUnexpected,
                    FinancialReconciliationIntegrityStatus.CriticalConflict,
                    "This reconciliation outcome performed no new account posting but has ledger movement evidence.");
            return;
        }

        var ledgerRequired = execution.SettlementJournalId.HasValue
                             && journals.Any(journal => journal.Id == execution.SettlementJournalId
                                                        && journal.RequiresBankAccountTransaction);
        if (!ledgerRequired && linked.Count == 0) return;

        if (linked.Count == 0)
        {
            add(FinancialReconciliationIntegrityReasonCode.BankAccountLedgerMissing,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The reconciliation posting has no matching Bank Account transaction.");
            return;
        }

        if (linked.Count != 1)
        {
            add(FinancialReconciliationIntegrityReasonCode.BankAccountLedgerMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The reconciliation posting has duplicate Bank Account transaction evidence.");
            return;
        }

        var transaction = linked[0];
        if (transaction.TransactionType != BankAccountTransactionType.ReconciliationChequePosting
            || transaction.Direction != BankAccountTransactionDirection.Credit
            || transaction.BankAccountId != execution.BankAccountId
            || transaction.PaymentId != execution.PaymentId
            || transaction.ChequeId != execution.ChequeId
            || transaction.ChequeSettlementJournalId != execution.SettlementJournalId
            || transaction.Amount != execution.Amount
            || transaction.BalanceBefore != execution.BankBalanceBefore
            || transaction.BalanceAfter != execution.BankBalanceAfter
            || transaction.TransactionDate.Date != execution.ConfirmedSettlementDate?.Date)
            add(FinancialReconciliationIntegrityReasonCode.BankAccountLedgerMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The Bank Account transaction does not match the reconciliation execution and settlement journal.");
    }

    private static void ValidateCase(
        FinancialReconciliationExecution execution,
        FinancialReconciliationCase item,
        Action<FinancialReconciliationIntegrityReasonCode, FinancialReconciliationIntegrityStatus, string> add)
    {
        if (item.Status != FinancialReconciliationCaseStatus.Executed)
            add(FinancialReconciliationIntegrityReasonCode.CaseStatusMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The reconciliation Case is no longer in its terminal Executed state.");
        if (execution.FinancialReconciliationCaseId != item.Id
            || execution.PaymentId != item.PaymentId
            || execution.ChequeId != item.ChequeId)
            add(FinancialReconciliationIntegrityReasonCode.RelationshipMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "Execution Payment/Cheque relationships no longer match the approved Case.");
        if (execution.Decision != item.ProposedDecision
            || OutcomeFor(execution.Decision) != execution.FinancialOutcome)
            add(FinancialReconciliationIntegrityReasonCode.DecisionMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The executed decision or outcome differs from the approved typed decision.");
        if (!item.SnapshotExecutionFactsCaptured
            || execution.PaymentStateBefore != item.SnapshotPaymentState
            || execution.ChequeStatusBefore != item.SnapshotChequeStatus
            || execution.ChequeId != item.SnapshotChequeId)
            add(FinancialReconciliationIntegrityReasonCode.ExecutionSnapshotMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The execution before-state does not agree with the immutable approved snapshot.");

        var parameterMismatch = execution.FinancialOutcome switch
        {
            FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted =>
                item.PostingKnowledge != FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted
                || execution.BankAccountId != item.ProposedBankAccountId
                || execution.ConfirmedSettlementDate?.Date != item.ProposedSettlementDate?.Date,
            FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation =>
                item.PostingKnowledge != FinancialReconciliationPostingKnowledge.ConfirmedNotPosted
                || execution.BankAccountId != item.ProposedBankAccountId
                || execution.ConfirmedSettlementDate?.Date != item.ProposedSettlementDate?.Date,
            FinancialReconciliationOutcome.ConfirmedReturned =>
                item.PostingKnowledge is FinancialReconciliationPostingKnowledge.Unknown
                    or FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted
                || execution.ConfirmedReturnDate?.Date != item.ProposedReturnDate?.Date
                || !string.Equals(execution.ConfirmedReturnReason, item.ProposedReturnReason,
                    StringComparison.Ordinal),
            FinancialReconciliationOutcome.PlaceholderRemovedNoCollection =>
                item.PostingKnowledge != FinancialReconciliationPostingKnowledge.NotApplicable,
            _ => true
        };
        if (parameterMismatch)
            add(FinancialReconciliationIntegrityReasonCode.ExecutionSnapshotMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "Execution dates, account, reason, or posting knowledge differ from the approved parameters.");
    }

    private static void ValidateHistoricalAlreadyPosted(
        FinancialReconciliationExecution execution,
        FinancialReconciliationCase? reconciliationCase,
        PaymentEntity? payment,
        Cheque? originalCheque,
        IReadOnlyList<ChequeSettlementJournal> journals,
        IReadOnlyList<FinancialReconciliationEvidence> evidence,
        Action<FinancialReconciliationIntegrityReasonCode, FinancialReconciliationIntegrityStatus, string> add)
    {
        ValidateOriginalCheque(execution, payment, originalCheque, add);
        ValidateClearState(execution, payment, originalCheque, add);
        if (execution.SettlementJournalId.HasValue
            || execution.BankBalanceBefore.HasValue
            || execution.BankBalanceAfter.HasValue)
            add(FinancialReconciliationIntegrityReasonCode.ExecutionSnapshotMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "Historical-already-posted execution incorrectly records a new posting movement.");
        if (originalCheque?.DateOfCollect?.Date != execution.ConfirmedSettlementDate?.Date)
            add(FinancialReconciliationIntegrityReasonCode.SettlementDateMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The confirmed historical settlement date differs from the Cheque clearance date.");
        if (originalCheque != null && originalCheque.BankAccountsId != execution.BankAccountId
            || reconciliationCase != null && reconciliationCase.ProposedBankAccountId != execution.BankAccountId)
            add(FinancialReconciliationIntegrityReasonCode.BankAccountMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The historical account differs between the approved Case, execution, and Cheque.");
        foreach (var journal in journals)
        {
            var looksLikeDuplicatePosting = !journal.IsDeleted
                                            && journal.PaymentId == execution.PaymentId
                                            && journal.ChequeId == execution.ChequeId
                                            && journal.BankAccountId == execution.BankAccountId
                                            && journal.Amount == execution.Amount
                                            && journal.SettlementDate.Date == execution.ConfirmedSettlementDate?.Date;
            add(FinancialReconciliationIntegrityReasonCode.SettlementJournalUnexpected,
                looksLikeDuplicatePosting
                    ? FinancialReconciliationIntegrityStatus.CriticalConflict
                    : FinancialReconciliationIntegrityStatus.ReviewRequired,
                looksLikeDuplicatePosting
                    ? "A normal posting journal conflicts with the already-posted historical outcome."
                    : "Unexpected journal evidence requires review to determine whether it is related.");
        }
        RequireEvidence(evidence, false, add);
    }

    private static void ValidatePostedDuringReconciliation(
        FinancialReconciliationExecution execution,
        FinancialReconciliationCase? reconciliationCase,
        PaymentEntity? payment,
        Cheque? originalCheque,
        IReadOnlyList<ChequeSettlementJournal> journals,
        IReadOnlyList<FinancialReconciliationEvidence> evidence,
        Action<FinancialReconciliationIntegrityReasonCode, FinancialReconciliationIntegrityStatus, string> add)
    {
        ValidateOriginalCheque(execution, payment, originalCheque, add);
        ValidateClearState(execution, payment, originalCheque, add);
        var journal = execution.SettlementJournalId.HasValue
            ? journals.SingleOrDefault(item => item.Id == execution.SettlementJournalId.Value)
            : null;
        if (journal == null || journal.IsDeleted)
            add(FinancialReconciliationIntegrityReasonCode.SettlementJournalMissing,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The posting execution no longer has its required settlement journal.");
        else if (journal.PaymentId != execution.PaymentId
                 || journal.ChequeId != execution.ChequeId
                 || journal.Amount != execution.Amount
                 || journal.SettlementType != ChequeSettlementType.Clearance)
            add(FinancialReconciliationIntegrityReasonCode.SettlementJournalMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The settlement journal Payment, Cheque, amount, or type differs from the execution.");
        if (journals.Count(item => !item.IsDeleted) != 1)
            add(FinancialReconciliationIntegrityReasonCode.SettlementJournalMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The posted Cheque has missing or competing settlement evidence.");
        if (journal != null
            && (journal.BankAccountId != execution.BankAccountId
                || reconciliationCase != null && reconciliationCase.ProposedBankAccountId != execution.BankAccountId))
            add(FinancialReconciliationIntegrityReasonCode.BankAccountMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The journal account differs from the approved and executed historical account.");
        if (journal != null
            && (journal.SettlementDate.Date != execution.ConfirmedSettlementDate?.Date
                || originalCheque?.DateOfCollect?.Date != execution.ConfirmedSettlementDate?.Date))
            add(FinancialReconciliationIntegrityReasonCode.SettlementDateMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "Execution, journal, and Cheque settlement dates do not agree.");
        if (!execution.BankBalanceBefore.HasValue
            || !execution.BankBalanceAfter.HasValue
            || execution.BankBalanceAfter.Value - execution.BankBalanceBefore.Value != execution.Amount)
            add(FinancialReconciliationIntegrityReasonCode.SettlementJournalMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "Recorded execution balance arithmetic does not equal the posted amount.");
        RequireEvidence(evidence, false, add);
    }

    private static void ValidateReturned(
        FinancialReconciliationExecution execution,
        FinancialReconciliationCase? reconciliationCase,
        PaymentEntity? payment,
        Cheque? originalCheque,
        IReadOnlyList<ChequeSettlementJournal> journals,
        IReadOnlyList<FinancialReconciliationEvidence> evidence,
        Action<FinancialReconciliationIntegrityReasonCode, FinancialReconciliationIntegrityStatus, string> add)
    {
        ValidateOriginalCheque(execution, payment, originalCheque, add);
        if (payment != null && payment.State != State.BouncePayment)
            add(FinancialReconciliationIntegrityReasonCode.PaymentStateMismatch,
                FinancialReconciliationIntegrityStatus.ReviewRequired,
                "The returned reconciliation Payment is no longer marked Returned.");
        if (originalCheque != null && originalCheque.Status != ChequeStatus.Returned)
            add(FinancialReconciliationIntegrityReasonCode.ChequeStateMismatch,
                FinancialReconciliationIntegrityStatus.ReviewRequired,
                "The reconciled Cheque is no longer Returned.");
        if (execution.BankAccountId.HasValue || execution.SettlementJournalId.HasValue
            || execution.BankBalanceBefore.HasValue || execution.BankBalanceAfter.HasValue)
            add(FinancialReconciliationIntegrityReasonCode.ExecutionSnapshotMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "A returned execution incorrectly records Bank Account posting evidence.");
        if (originalCheque?.ReturnedDate?.Date != execution.ConfirmedReturnDate?.Date
            || reconciliationCase?.ProposedReturnDate?.Date != execution.ConfirmedReturnDate?.Date
            || !string.Equals(originalCheque?.ReturnReason, execution.ConfirmedReturnReason,
                StringComparison.Ordinal)
            || !string.Equals(reconciliationCase?.ProposedReturnReason, execution.ConfirmedReturnReason,
                StringComparison.Ordinal))
            add(FinancialReconciliationIntegrityReasonCode.ReturnEvidenceMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "Return date or reason differs between approval, execution, and current Cheque evidence.");
        if (journals.Count > 0)
            add(FinancialReconciliationIntegrityReasonCode.SettlementJournalUnexpected,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "A returned reconciliation has incompatible settlement journal evidence. Financial compensating entry may be required; automatic correction is unavailable.");
        RequireEvidence(evidence, true, add);
    }

    private static void ValidatePlaceholder(
        FinancialReconciliationExecution execution,
        FinancialReconciliationCase? reconciliationCase,
        PaymentEntity? payment,
        Cheque? originalCheque,
        IReadOnlyList<ChequeSettlementJournal> journals,
        Action<FinancialReconciliationIntegrityReasonCode, FinancialReconciliationIntegrityStatus, string> add)
    {
        if (!execution.ChequeId.HasValue || originalCheque == null || originalCheque.IsDeleted)
            add(FinancialReconciliationIntegrityReasonCode.OriginalChequeMissing,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The preserved original placeholder Cheque audit evidence is missing or deleted.");
        if (reconciliationCase != null
            && (execution.ChequeId != reconciliationCase.ChequeId
                || execution.ChequeId != reconciliationCase.SnapshotChequeId))
            add(FinancialReconciliationIntegrityReasonCode.RelationshipMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The execution no longer identifies the original approved placeholder Cheque.");
        if (payment != null)
        {
            if (payment.State != State.PendingPayment || payment.TypeOfPayment != TypeOfPayment.Cheque)
                add(FinancialReconciliationIntegrityReasonCode.PaymentStateMismatch,
                    FinancialReconciliationIntegrityStatus.ReviewRequired,
                    "The placeholder reconciliation Payment is no longer a pending Cheque obligation.");
            if (payment.ChqeueId.HasValue || payment.Chqeue != null)
                add(FinancialReconciliationIntegrityReasonCode.RelationshipMismatch,
                    FinancialReconciliationIntegrityStatus.ReviewRequired,
                    payment.ChqeueId == execution.ChequeId
                        ? "The Payment was relinked to the same historical placeholder Cheque."
                        : "The Payment acquired a Cheque relationship after placeholder reconciliation.");
        }
        if (execution.BankAccountId.HasValue || execution.SettlementJournalId.HasValue
            || execution.BankBalanceBefore.HasValue || execution.BankBalanceAfter.HasValue)
            add(FinancialReconciliationIntegrityReasonCode.ExecutionSnapshotMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "Placeholder removal incorrectly records Bank Account posting evidence.");
        if (journals.Count > 0)
            add(FinancialReconciliationIntegrityReasonCode.SettlementJournalUnexpected,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The removed placeholder has unexpected financial settlement evidence.");
    }

    private static void ValidateOriginalCheque(
        FinancialReconciliationExecution execution,
        PaymentEntity? payment,
        Cheque? cheque,
        Action<FinancialReconciliationIntegrityReasonCode, FinancialReconciliationIntegrityStatus, string> add)
    {
        if (!execution.ChequeId.HasValue || cheque == null || cheque.IsDeleted)
        {
            add(FinancialReconciliationIntegrityReasonCode.OriginalChequeMissing,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The original Cheque required by the execution audit trail is missing or deleted.");
            return;
        }
        if (payment != null && (payment.ChqeueId != execution.ChequeId || payment.Chqeue?.Id != execution.ChequeId))
            add(FinancialReconciliationIntegrityReasonCode.RelationshipMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The current Payment/Cheque relationship differs from the executed relationship.");
        if (cheque.Amount != execution.Amount)
            add(FinancialReconciliationIntegrityReasonCode.AmountMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The original Cheque amount differs from the execution amount.");
    }

    private static void ValidateClearState(
        FinancialReconciliationExecution execution,
        PaymentEntity? payment,
        Cheque? cheque,
        Action<FinancialReconciliationIntegrityReasonCode, FinancialReconciliationIntegrityStatus, string> add)
    {
        if (payment != null && payment.State != State.ClearPayment)
            add(FinancialReconciliationIntegrityReasonCode.PaymentStateMismatch,
                FinancialReconciliationIntegrityStatus.ReviewRequired,
                "The collected reconciliation Payment is no longer marked Collected.");
        if (cheque != null && cheque.Status != ChequeStatus.Withdrawn)
            add(FinancialReconciliationIntegrityReasonCode.ChequeStateMismatch,
                FinancialReconciliationIntegrityStatus.ReviewRequired,
                "The collected reconciliation Cheque is no longer marked Cleared.");
        if (execution.PaymentStateAfter != State.ClearPayment
            || execution.ChequeStatusAfter != ChequeStatus.Withdrawn)
            add(FinancialReconciliationIntegrityReasonCode.ExecutionSnapshotMismatch,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                "The execution's recorded after-state does not represent cleared collection.");
    }

    private static void RequireEvidence(
        IReadOnlyList<FinancialReconciliationEvidence> evidence,
        bool returned,
        Action<FinancialReconciliationIntegrityReasonCode, FinancialReconciliationIntegrityStatus, string> add)
    {
        var types = evidence.Where(item => !item.IsDeleted)
            .Select(item => item.EvidenceType).ToHashSet();
        var present = returned
            ? types.Any(type => type is FinancialReconciliationEvidenceType.ReturnDocument
                or FinancialReconciliationEvidenceType.BankStatement)
            : types.Any(type => type is FinancialReconciliationEvidenceType.BankStatement
                or FinancialReconciliationEvidenceType.BankReceipt
                or FinancialReconciliationEvidenceType.CollectionProof
                or FinancialReconciliationEvidenceType.AccountantConfirmation);
        if (!present)
            add(FinancialReconciliationIntegrityReasonCode.EvidenceMissing,
                FinancialReconciliationIntegrityStatus.CriticalConflict,
                returned
                    ? "Required bank return evidence is no longer preserved on the executed Case."
                    : "Required clearance evidence is no longer preserved on the executed Case.");
    }

    private static FinancialCollectionStatus ExpectedFinancialStatus(FinancialReconciliationOutcome outcome) =>
        outcome switch
        {
            FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted => FinancialCollectionStatus.Collected,
            FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation => FinancialCollectionStatus.Collected,
            FinancialReconciliationOutcome.ConfirmedReturned => FinancialCollectionStatus.Returned,
            FinancialReconciliationOutcome.PlaceholderRemovedNoCollection => FinancialCollectionStatus.Outstanding,
            _ => FinancialCollectionStatus.ReviewRequired
        };

    private static string ExpectedSummary(FinancialReconciliationOutcome outcome) => outcome switch
    {
        FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted =>
            "Executed Case; legacy Collected Payment; Cleared Cheque; approved settlement account/date; no reconciliation posting journal.",
        FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation =>
            "Executed Case; legacy Collected Payment; Cleared Cheque; one matching settlement journal and valid recorded balance arithmetic.",
        FinancialReconciliationOutcome.ConfirmedReturned =>
            "Executed Case; legacy Returned Payment; Returned Cheque with approved date/reason; no posting journal or account movement.",
        FinancialReconciliationOutcome.PlaceholderRemovedNoCollection =>
            "Executed Case; pending Cheque obligation with no linked physical Cheque; original placeholder preserved; no posting evidence.",
        _ => "Recognized typed reconciliation evidence."
    };

    private static FinancialReconciliationOutcome? OutcomeFor(FinancialReconciliationDecision decision) =>
        decision switch
        {
            FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted =>
                FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted,
            FinancialReconciliationDecision.ConfirmClearanceRequiresPosting =>
                FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation,
            FinancialReconciliationDecision.ConfirmChequeReturned =>
                FinancialReconciliationOutcome.ConfirmedReturned,
            FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists =>
                FinancialReconciliationOutcome.PlaceholderRemovedNoCollection,
            _ => null
        };
}
