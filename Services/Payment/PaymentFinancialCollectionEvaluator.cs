using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using Microsoft.EntityFrameworkCore;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Services.Payment;

/// <summary>
/// Interprets collection evidence without changing any entity or calling
/// SaveChanges. Construction without a context supports the pure evaluation path;
/// supplying the DI context additionally enables batched database loading.
/// </summary>
public sealed class PaymentFinancialCollectionEvaluator : IPaymentFinancialCollectionEvaluator
{
    private readonly AppDbContext? _context;

    public PaymentFinancialCollectionEvaluator(AppDbContext? context = null)
    {
        _context = context;
    }

    public FinancialCollectionEvaluation Evaluate(PaymentFinancialCollectionEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(evidence.Payment);

        var payment = evidence.Payment;
        if (payment.IsDeleted)
            return Review(payment, "PAYMENT_DELETED", "A deleted Payment cannot be treated as collection evidence.");

        if (payment.State == State.FrozenLegal)
            return new(payment.Id, FinancialCollectionStatus.FrozenLegal, "FROZEN_LEGAL", "Installment is frozen under Legal Action.");

        if (payment.State == State.BadDebt)
            return new(payment.Id, FinancialCollectionStatus.BadDebt, "BAD_DEBT", "Installment was permanently marked as Uncollectible / Bad Debt.");

        if (payment.State == State.Voided)
            return new(payment.Id, FinancialCollectionStatus.Voided, "VOIDED_EARLY_TERMINATION", "Installment was voided due to Early Termination.");

        if (payment.State == State.CasePayment)
        {
            return Review(
                payment,
                "CASE_PAYMENT_REQUIRES_REVIEW",
                "A legal/case state does not prove that money was collected.");
        }

        if (payment.WorkflowGeneration.HasValue
            && payment.WorkflowGeneration != PaymentWorkflowGeneration.V2)
        {
            return Review(
                payment,
                "UNKNOWN_WORKFLOW_GENERATION",
                "The Payment workflow generation is not recognized and cannot be interpreted safely.");
        }

        var integrityFailure = ValidateMethodIntegrity(payment);
        if (integrityFailure != null)
            return Review(payment, integrityFailure.Value.Code, integrityFailure.Value.Reason);

        var reconciliationExecutions = evidence.ReconciliationExecutions ?? [];
        if (reconciliationExecutions.Count > 0)
            return EvaluateReconciliationExecution(evidence, reconciliationExecutions);

        return payment.TypeOfPayment switch
        {
            TypeOfPayment.Cash => EvaluateCash(evidence),
            TypeOfPayment.BankTransfer => EvaluateTransfer(evidence),
            TypeOfPayment.Cheque => EvaluateCheque(evidence),
            _ => Review(payment, "UNKNOWN_PAYMENT_METHOD", "The Payment method is not recognized.")
        };
    }

    public async Task<IReadOnlyDictionary<int, FinancialCollectionEvaluation>> EvaluateManyAsync(
        IReadOnlyCollection<int> paymentIds,
        CancellationToken cancellationToken = default)
    {
        if (_context == null)
        {
            throw new InvalidOperationException(
                "Batch evaluation requires PaymentFinancialCollectionEvaluator to be created with AppDbContext.");
        }

        if (paymentIds.Count == 0)
            return new Dictionary<int, FinancialCollectionEvaluation>();

        var requestedIds = paymentIds.Distinct().ToArray();
        var payments = await _context.Payments
            .AsNoTracking()
            .Where(payment => requestedIds.Contains(payment.Id))
            .Include(payment => payment.Cash)
            .Include(payment => payment.Transfer)
            .Include(payment => payment.Chqeue)
                .ThenInclude(cheque => cheque!.BankAccounts)
            .Include(payment => payment.Chqeue)
                .ThenInclude(cheque => cheque!.BankBatch)
            .Include(payment => payment.Chqeue)
                .ThenInclude(cheque => cheque!.Settlements.Where(settlement => !settlement.IsDeleted))
            .ToListAsync(cancellationToken);

        var chequeIds = payments
            .Where(payment => payment.ChqeueId.HasValue)
            .Select(payment => payment.ChqeueId!.Value)
            .Distinct()
            .ToArray();

        var journalQuery = _context.ChequeSettlementJournals
            .AsNoTracking()
            .Where(journal => requestedIds.Contains(journal.PaymentId));
        if (chequeIds.Length > 0)
        {
            journalQuery = _context.ChequeSettlementJournals
                .AsNoTracking()
                .Where(journal => requestedIds.Contains(journal.PaymentId)
                                  || chequeIds.Contains(journal.ChequeId));
        }

        var journals = await journalQuery.ToListAsync(cancellationToken);
        var executions = await _context.FinancialReconciliationExecutions
            .AsNoTracking()
            .Include(execution => execution.ReconciliationCase)
            .Where(execution => !execution.IsDeleted && requestedIds.Contains(execution.PaymentId))
            .ToListAsync(cancellationToken);
        var chequeSettlements = payments
            .Where(payment => payment.Chqeue != null)
            .SelectMany(payment => payment.Chqeue!.Settlements)
            .Where(settlement => !settlement.IsDeleted)
            .ToList();
        var settlementIds = chequeSettlements.Select(settlement => settlement.Id).Distinct().ToArray();

        var ledgerTransactions = await _context.BankAccountTransactions
            .AsNoTracking()
            .Where(transaction => (transaction.PaymentId.HasValue
                                   && requestedIds.Contains(transaction.PaymentId.Value))
                                  || (transaction.ChequeSettlementId.HasValue
                                      && settlementIds.Contains(transaction.ChequeSettlementId.Value)))
            .ToListAsync(cancellationToken);
        var paymentLinkCounts = new Dictionary<int, int>();
        var depositLinkCounts = new Dictionary<int, int>();
        var refundLinkCounts = new Dictionary<int, int>();

        if (chequeIds.Length > 0)
        {
            paymentLinkCounts = await _context.Payments
                .AsNoTracking()
                .Where(payment => !payment.IsDeleted
                                  && payment.ChqeueId.HasValue
                                  && chequeIds.Contains(payment.ChqeueId.Value))
                .GroupBy(payment => payment.ChqeueId!.Value)
                .Select(group => new { ChequeId = group.Key, Count = group.Count() })
                .ToDictionaryAsync(item => item.ChequeId, item => item.Count, cancellationToken);

            depositLinkCounts = await _context.Deposits
                .AsNoTracking()
                .Where(deposit => !deposit.IsDeleted
                                  && deposit.ChequeId.HasValue
                                  && chequeIds.Contains(deposit.ChequeId.Value))
                .GroupBy(deposit => deposit.ChequeId!.Value)
                .Select(group => new { ChequeId = group.Key, Count = group.Count() })
                .ToDictionaryAsync(item => item.ChequeId, item => item.Count, cancellationToken);

            refundLinkCounts = await _context.Refunds
                .AsNoTracking()
                .Where(refund => !refund.IsDeleted
                                 && refund.ChqeueId.HasValue
                                 && chequeIds.Contains(refund.ChqeueId.Value))
                .GroupBy(refund => refund.ChqeueId!.Value)
                .Select(group => new { ChequeId = group.Key, Count = group.Count() })
                .ToDictionaryAsync(item => item.ChequeId, item => item.Count, cancellationToken);
        }

        return payments.ToDictionary(
            payment => payment.Id,
            payment =>
            {
                var chequeId = payment.ChqeueId;
                var relevantJournals = journals
                    .Where(journal => journal.PaymentId == payment.Id
                                      || chequeId.HasValue && journal.ChequeId == chequeId.Value)
                    .ToList();
                var relevantSettlements = chequeId.HasValue
                    ? chequeSettlements.Where(settlement => settlement.ChequeId == chequeId.Value).ToList()
                    : new List<ChequeSettlement>();
                var relevantSettlementIds = relevantSettlements.Select(settlement => settlement.Id).ToHashSet();
                return Evaluate(new PaymentFinancialCollectionEvidence(
                    payment,
                    relevantJournals,
                    Count(paymentLinkCounts, chequeId),
                    Count(depositLinkCounts, chequeId),
                    Count(refundLinkCounts, chequeId),
                    executions.Where(execution => execution.PaymentId == payment.Id).ToList(),
                    ledgerTransactions.Where(transaction =>
                        transaction.PaymentId == payment.Id
                        || (transaction.ChequeSettlementId.HasValue
                            && relevantSettlementIds.Contains(transaction.ChequeSettlementId.Value)))
                        .ToList(),
                    relevantSettlements));
            });
    }

    private static FinancialCollectionEvaluation EvaluateReconciliationExecution(
        PaymentFinancialCollectionEvidence evidence,
        IReadOnlyList<FinancialReconciliationExecution> executions)
    {
        var payment = evidence.Payment;
        if (payment.WorkflowGeneration.HasValue)
            return Review(payment, "RECONCILIATION_EXECUTION_ON_V2",
                "Legacy reconciliation execution evidence cannot replace V2 integrity requirements.");
        if (payment.TypeOfPayment != TypeOfPayment.Cheque || executions.Count != 1)
            return Review(payment, "RECONCILIATION_EXECUTION_INVALID",
                "Reconciliation execution evidence is duplicated or attached to an incompatible Payment method.");

        var execution = executions[0];
        var reconciliationCase = execution.ReconciliationCase;
        if (execution.IsDeleted
            || reconciliationCase == null
            || reconciliationCase.IsDeleted
            || reconciliationCase.Status != FinancialReconciliationCaseStatus.Executed
            || execution.FinancialReconciliationCaseId != reconciliationCase.Id
            || execution.PaymentId != payment.Id
            || reconciliationCase.PaymentId != payment.Id
            || execution.Decision != reconciliationCase.ProposedDecision
            || execution.Amount != payment.Amount)
        {
            return Review(payment, "RECONCILIATION_EXECUTION_INVALID",
                "The durable reconciliation execution does not match its executed Case and Payment.");
        }

        var cheque = payment.Chqeue;
        var matchingCheque = cheque != null
                             && !cheque.IsDeleted
                             && payment.ChqeueId == cheque.Id
                             && execution.ChequeId == cheque.Id
                             && reconciliationCase.ChequeId == cheque.Id
                             && cheque.Amount == payment.Amount;
        switch (execution.FinancialOutcome)
        {
            case FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted:
                if (execution.Decision != FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted
                    || !matchingCheque
                    || payment.State != State.ClearPayment
                    || cheque!.Status != ChequeStatus.Withdrawn
                    || !execution.ConfirmedSettlementDate.HasValue
                    || cheque.DateOfCollect?.Date != execution.ConfirmedSettlementDate.Value.Date
                    || reconciliationCase.ProposedSettlementDate?.Date != execution.ConfirmedSettlementDate.Value.Date
                    || !execution.BankAccountId.HasValue
                    || cheque.BankAccountsId != execution.BankAccountId
                    || evidence.SettlementJournals.Count != 0
                    || (evidence.BankAccountTransactions ?? []).Any(transaction =>
                        transaction.FinancialReconciliationExecutionId == execution.Id))
                    return InvalidExecution(payment);
                return Collected(payment, execution.ConfirmedSettlementDate,
                    "RECONCILED_HISTORICAL_CLEARANCE_ALREADY_POSTED",
                    "An executed reconciliation confirms historical collection without a new financial posting.",
                    bankAccountId: execution.BankAccountId);

            case FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation:
                var journal = evidence.SettlementJournals.Count == 1
                    ? evidence.SettlementJournals[0]
                    : null;
                if (execution.Decision != FinancialReconciliationDecision.ConfirmClearanceRequiresPosting
                    || !matchingCheque
                    || payment.State != State.ClearPayment
                    || cheque!.Status != ChequeStatus.Withdrawn
                    || !execution.ConfirmedSettlementDate.HasValue
                    || cheque.DateOfCollect?.Date != execution.ConfirmedSettlementDate.Value.Date
                    || reconciliationCase.ProposedSettlementDate?.Date != execution.ConfirmedSettlementDate.Value.Date
                    || !execution.BankAccountId.HasValue
                    || cheque.BankAccountsId != execution.BankAccountId
                    || journal == null
                    || journal.IsDeleted
                    || execution.SettlementJournalId != journal.Id
                    || journal.PaymentId != payment.Id
                    || journal.ChequeId != cheque.Id
                    || journal.BankAccountId != execution.BankAccountId
                    || journal.Amount != execution.Amount
                    || journal.SettlementType != ChequeSettlementType.Clearance
                    || journal.SettlementDate.Date != execution.ConfirmedSettlementDate.Value.Date
                    || execution.BankBalanceBefore is null
                    || execution.BankBalanceAfter != execution.BankBalanceBefore + execution.Amount
                    || !HasMatchingReconciliationLedger(evidence, execution, journal))
                    return InvalidExecution(payment);
                return Collected(payment, execution.ConfirmedSettlementDate,
                    "RECONCILED_CLEARANCE_POSTED",
                    "An executed reconciliation and matching settlement journal confirm collection.",
                    journal.Id,
                    execution.BankAccountId);

            case FinancialReconciliationOutcome.ConfirmedReturned:
                if (execution.Decision != FinancialReconciliationDecision.ConfirmChequeReturned
                    || !matchingCheque
                    || payment.State != State.BouncePayment
                    || cheque!.Status != ChequeStatus.Returned
                    || !execution.ConfirmedReturnDate.HasValue
                    || cheque.ReturnedDate?.Date != execution.ConfirmedReturnDate.Value.Date
                    || reconciliationCase.ProposedReturnDate?.Date != execution.ConfirmedReturnDate.Value.Date
                    || string.IsNullOrWhiteSpace(execution.ConfirmedReturnReason)
                    || !string.Equals(cheque.ReturnReason, execution.ConfirmedReturnReason, StringComparison.Ordinal)
                    || evidence.SettlementJournals.Count != 0)
                    return InvalidExecution(payment);
                return Returned(payment, "RECONCILED_CHEQUE_RETURNED",
                    "An executed reconciliation confirms the Cheque was returned without a collection posting.");

            case FinancialReconciliationOutcome.PlaceholderRemovedNoCollection:
                if (execution.Decision != FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists
                    || payment.State != State.PendingPayment
                    || payment.ChqeueId.HasValue
                    || payment.Chqeue != null
                    || !execution.ChequeId.HasValue
                    || reconciliationCase.ChequeId != execution.ChequeId
                    || reconciliationCase.SnapshotChequeId != execution.ChequeId
                    || evidence.SettlementJournals.Count != 0)
                    return InvalidExecution(payment);
                return Outstanding(payment, "RECONCILED_PLACEHOLDER_REMOVED",
                    "The legacy placeholder Cheque was removed; the financial obligation remains outstanding.");

            default:
                return InvalidExecution(payment);
        }
    }

    private static FinancialCollectionEvaluation InvalidExecution(PaymentEntity payment) =>
        Review(payment, "RECONCILIATION_EXECUTION_INVALID",
            "The executed reconciliation evidence conflicts with the current financial records.");

    private static bool HasMatchingReconciliationLedger(
        PaymentFinancialCollectionEvidence evidence,
        FinancialReconciliationExecution execution,
        ChequeSettlementJournal journal)
    {
        if (!journal.RequiresBankAccountTransaction)
            return true;
        var matches = (evidence.BankAccountTransactions ?? []).Where(transaction =>
                transaction.TransactionType == BankAccountTransactionType.ReconciliationChequePosting
                && transaction.FinancialReconciliationExecutionId == execution.Id
                && transaction.ChequeSettlementJournalId == journal.Id
                && transaction.PaymentId == execution.PaymentId
                && transaction.ChequeId == execution.ChequeId
                && transaction.BankAccountId == execution.BankAccountId
                && transaction.Direction == BankAccountTransactionDirection.Credit
                && transaction.Amount == execution.Amount
                && transaction.BalanceBefore == execution.BankBalanceBefore
                && transaction.BalanceAfter == execution.BankBalanceAfter
                && transaction.TransactionDate.Date == execution.ConfirmedSettlementDate!.Value.Date)
            .ToList();
        return matches.Count == 1;
    }

    private static FinancialCollectionEvaluation EvaluateCash(
        PaymentFinancialCollectionEvidence evidence)
    {
        var payment = evidence.Payment;
        if (evidence.SettlementJournals.Count > 0)
            return Review(payment, "UNEXPECTED_CHEQUE_JOURNAL", "A Cash Payment has cheque settlement evidence.");

        if (payment.State == State.PendingPayment && payment.Cash == null && !payment.CashId.HasValue)
            return Outstanding(payment, "CASH_NOT_RECORDED", "The Cash obligation has not been recorded as received.");

        if (payment.State != State.ClearPayment)
            return Review(payment, "INVALID_CASH_STATE", "The Cash Payment state and method record are inconsistent.");

        if (payment.Cash == null || payment.Cash.IsDeleted || payment.Cash.Amount != payment.Amount)
        {
            return Review(
                payment,
                "INVALID_CASH_EVIDENCE",
                "A cleared Cash Payment requires one active, amount-matching Cash record.");
        }

        if (payment.Cash.RequiresBankAccountTransaction
            && !HasMatchingLedger(
                evidence,
                BankAccountTransactionType.CashPaymentReceipt,
                payment,
                payment.Cash.Id,
                payment.Cash.ReceivedDate))
            return Review(payment, "CASH_LEDGER_MISSING",
                "This post-ledger Cash collection has no matching Bank Account transaction.");

        return Collected(
            payment,
            payment.Cash.ReceivedDate,
            "CASH_RECEIVED",
            "The active Cash record confirms collection.");
    }

    private static FinancialCollectionEvaluation EvaluateTransfer(
        PaymentFinancialCollectionEvidence evidence)
    {
        var payment = evidence.Payment;
        if (evidence.SettlementJournals.Count > 0)
            return Review(payment, "UNEXPECTED_CHEQUE_JOURNAL", "A Transfer Payment has cheque settlement evidence.");

        if (payment.State == State.PendingPayment && payment.Transfer == null && !payment.TransferId.HasValue)
        {
            return Outstanding(
                payment,
                "TRANSFER_NOT_RECORDED",
                "The Transfer obligation has not been recorded as collected.");
        }

        if (payment.State != State.ClearPayment)
            return Review(payment, "INVALID_TRANSFER_STATE", "The Transfer Payment state and method record are inconsistent.");

        if (payment.Transfer == null || payment.Transfer.IsDeleted || payment.Transfer.Amount != payment.Amount)
        {
            return Review(
                payment,
                "INVALID_TRANSFER_EVIDENCE",
                "A cleared Transfer Payment requires one active, amount-matching Transfer record.");
        }

        if (payment.Transfer.RequiresBankAccountTransaction
            && !HasMatchingLedger(
                evidence,
                BankAccountTransactionType.TransferPaymentReceipt,
                payment,
                payment.Transfer.Id,
                payment.Transfer.DateOfCollect))
            return Review(payment, "TRANSFER_LEDGER_MISSING",
                "This post-ledger Transfer collection has no matching Bank Account transaction.");

        return Collected(
            payment,
            payment.Transfer.DateOfCollect,
            "TRANSFER_COLLECTED",
            payment.Transfer.DateOfCollect.HasValue
                ? "The active Transfer record confirms collection."
                : "The active Transfer record confirms collection, but no actual collection date was stored.",
            hasWarning: !payment.Transfer.DateOfCollect.HasValue);
    }

    private static FinancialCollectionEvaluation EvaluateCheque(
        PaymentFinancialCollectionEvidence evidence)
    {
        var payment = evidence.Payment;
        var isV2 = payment.WorkflowGeneration == PaymentWorkflowGeneration.V2;

        if (!isV2)
        {
            if (payment.State == State.PendingPayment
                && payment.Chqeue == null
                && !payment.ChqeueId.HasValue
                && evidence.SettlementJournals.Count == 0)
            {
                return Outstanding(
                    payment,
                    "LEGACY_CHEQUE_NOT_RECORDED",
                    "No physical cheque or settlement evidence is linked to this pending legacy obligation.",
                    hasWarning: true);
            }

            return Review(
                payment,
                "LEGACY_CHEQUE_AMBIGUOUS",
                "Legacy cheque records predate authoritative settlement evidence and require reconciliation.");
        }

        if (payment.Chqeue == null && !payment.ChqeueId.HasValue)
        {
            if (evidence.SettlementJournals.Count > 0)
                return Review(payment, "JOURNAL_WITHOUT_CHEQUE", "Settlement evidence exists without a linked Cheque.");

            return payment.State == State.PendingPayment
                ? Outstanding(payment, "CHEQUE_NOT_RECEIVED", "The expected physical cheque has not been received.")
                : Review(payment, "MISSING_CHEQUE", "This Payment state requires a linked Cheque.");
        }

        var cheque = payment.Chqeue!;
        if (cheque.IsDeleted)
            return Review(payment, "CHEQUE_DELETED", "The linked Cheque is deleted.");

        if (cheque.Amount != payment.Amount)
            return Review(payment, "CHEQUE_AMOUNT_MISMATCH", "Payment and Cheque amounts do not match.");

        if (evidence.ActivePaymentChequeLinks != 1
            || evidence.ActiveDepositChequeLinks != 0
            || evidence.ActiveRefundChequeLinks != 0)
        {
            return Review(
                payment,
                "MULTIPLE_CHEQUE_OWNERSHIP",
                "The Cheque is not owned exclusively by this one active Payment.");
        }

        if (evidence.SettlementJournals.Count > 1)
            return Review(payment, "DUPLICATE_SETTLEMENT_JOURNAL", "Multiple settlement journal entries reference this Payment or Cheque.");

        var journal = evidence.SettlementJournals.SingleOrDefault();
        if (journal != null && !IsValidJournal(payment, cheque, journal, out var journalFailure))
            return Review(payment, journalFailure.Code, journalFailure.Reason);
        if (journal?.RequiresBankAccountTransaction == true)
        {
            var executions = evidence.ReconciliationExecutions ?? [];
            var postedReconciliation = executions.SingleOrDefault(execution =>
                execution.FinancialOutcome == FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation);
            var expectedType = postedReconciliation == null
                ? BankAccountTransactionType.ChequeClearance
                : BankAccountTransactionType.ReconciliationChequePosting;
            var matching = (evidence.BankAccountTransactions ?? []).Where(transaction =>
                    transaction.TransactionType == expectedType
                    && transaction.PaymentId == payment.Id
                    && transaction.ChequeId == cheque.Id
                    && transaction.ChequeSettlementJournalId == journal.Id
                    && transaction.BankAccountId == journal.BankAccountId
                    && transaction.Amount == journal.Amount
                    && transaction.Direction == BankAccountTransactionDirection.Credit
                    && transaction.TransactionDate.Date == journal.SettlementDate.Date
                    && (postedReconciliation == null
                        ? !transaction.FinancialReconciliationExecutionId.HasValue
                        : transaction.FinancialReconciliationExecutionId == postedReconciliation.Id))
                .ToList();
            if (matching.Count != 1)
                return Review(payment, "CHEQUE_LEDGER_MISSING",
                    "This post-ledger Cheque clearance has missing or conflicting Bank Account transaction evidence.");
        }

        return (payment.State, cheque.Status, journal) switch
        {
            (State.PendingPayment, ChequeStatus.Received, null) when IsValidReceivedState(cheque) =>
                Awaiting(payment, "CHEQUE_RECEIVED", "The physical cheque is awaiting bank clearance."),

            (State.PendingPayment, ChequeStatus.SentToBank, null) when HasValidSettlementAccount(cheque) =>
                Awaiting(payment, "CHEQUE_SENT_TO_BANK", "The cheque is at the bank awaiting a result."),

            (State.ClearPayment, ChequeStatus.Withdrawn, not null) when HasValidSettlementAccount(cheque) =>
                Collected(
                    payment,
                    journal.SettlementDate,
                    "CHEQUE_CLEARANCE_POSTED",
                    "The withdrawn Cheque has matching authoritative settlement evidence.",
                    journal.Id,
                    journal.BankAccountId),

            (State.BouncePayment, ChequeStatus.Returned, null) when IsValidReturnedState(cheque) =>
                Returned(payment, "CHEQUE_RETURNED", "The bank returned the Cheque without a clearance posting."),

            (State.ClearPayment, ChequeStatus.Settled, null) when HasValidPostReturnSettlement(evidence, payment, cheque, out var settledDate, out var settledAccountId) =>
                Collected(
                    payment,
                    settledDate,
                    "CHEQUE_RETURNED_SETTLED",
                    "The returned Cheque was fully settled via verified post-return settlement postings.",
                    bankAccountId: settledAccountId),

            _ => Review(
                payment,
                "INVALID_CHEQUE_LIFECYCLE",
                "Payment, Cheque, and settlement evidence do not form a valid V2 lifecycle state.")
        };
    }

    private static bool HasValidPostReturnSettlement(
        PaymentFinancialCollectionEvidence evidence,
        PaymentEntity payment,
        Cheque cheque,
        out DateTime? latestSettlementDate,
        out int? latestBankAccountId)
    {
        latestSettlementDate = null;
        latestBankAccountId = null;

        if (!HasValidSettlementAccount(cheque)
            || !cheque.ReturnedDate.HasValue
            || string.IsNullOrWhiteSpace(cheque.ReturnReason))
        {
            return false;
        }

        var cleared = (evidence.ChequeSettlements ?? [])
            .Where(s => !s.IsDeleted
                        && s.ChequeId == cheque.Id
                        && s.Status == ChequeSettlementStatus.Cleared
                        && s.Method != ChequeSettlementMethod.Redeposit)
            .ToList();
        if (cleared.Count == 0 || cleared.Sum(s => s.Amount) < cheque.Amount + cheque.BounceFee)
            return false;

        var transactions = evidence.BankAccountTransactions ?? [];
        foreach (var settlement in cleared)
        {
            if (settlement.Amount <= 0)
                return false;

            if (settlement.RequiresBankAccountTransaction)
            {
                if (!settlement.TargetBankAccountId.HasValue)
                    return false;

                var expectedType = settlement.Method switch
                {
                    ChequeSettlementMethod.BankTransfer => BankAccountTransactionType.ReturnedChequeTransferSettlement,
                    ChequeSettlementMethod.Cash => BankAccountTransactionType.ReturnedChequeCashSettlement,
                    ChequeSettlementMethod.ReplacementCheque => BankAccountTransactionType.ReplacementChequeClearance,
                    _ => (BankAccountTransactionType?)null
                };
                var expectedChequeId = settlement.Method == ChequeSettlementMethod.ReplacementCheque
                    ? settlement.ReplacementChequeId
                    : cheque.Id;
                if (!expectedType.HasValue || !expectedChequeId.HasValue)
                    return false;

                var matches = transactions.Where(t =>
                        t.ChequeSettlementId == settlement.Id
                        && t.TransactionType == expectedType.Value
                        && t.BankAccountId == settlement.TargetBankAccountId.Value
                        && t.ChequeId == expectedChequeId.Value
                        && t.Amount == settlement.Amount
                        && t.Direction == BankAccountTransactionDirection.Credit)
                    .ToList();
                if (matches.Count != 1)
                    return false;
            }
        }

        var latest = cleared
            .OrderByDescending(s => s.ClearedDate ?? s.PaymentDate)
            .ThenByDescending(s => s.Id)
            .First();
        latestSettlementDate = latest.ClearedDate ?? latest.PaymentDate;
        latestBankAccountId = latest.TargetBankAccountId;
        return true;
    }

    private static bool HasMatchingLedger(
        PaymentFinancialCollectionEvidence evidence,
        BankAccountTransactionType type,
        PaymentEntity payment,
        int methodId,
        DateTime? eventDate)
    {
        var matches = (evidence.BankAccountTransactions ?? []).Where(transaction =>
                transaction.TransactionType == type
                && transaction.PaymentId == payment.Id
                && transaction.Amount == payment.Amount
                && transaction.Direction == BankAccountTransactionDirection.Credit
                && (type == BankAccountTransactionType.CashPaymentReceipt
                    ? transaction.CashId == methodId
                    : transaction.TransferId == methodId)
                && (!eventDate.HasValue || transaction.TransactionDate.Date == eventDate.Value.Date))
            .ToList();
        return matches.Count == 1;
    }

    private static (string Code, string Reason)? ValidateMethodIntegrity(PaymentEntity payment)
    {
        var hasCash = payment.CashId.HasValue || payment.Cash != null;
        var hasTransfer = payment.TransferId.HasValue || payment.Transfer != null;
        var hasCheque = payment.ChqeueId.HasValue || payment.Chqeue != null;

        if ((payment.CashId.HasValue && payment.Cash == null)
            || (payment.TransferId.HasValue && payment.Transfer == null)
            || (payment.ChqeueId.HasValue && payment.Chqeue == null))
        {
            return ("MISSING_METHOD_RELATIONSHIP", "A method foreign key has no corresponding loaded method record.");
        }

        if (payment.CashId.HasValue && payment.Cash is { Id: > 0 } && payment.CashId != payment.Cash.Id
            || payment.TransferId.HasValue && payment.Transfer is { Id: > 0 } && payment.TransferId != payment.Transfer.Id
            || payment.ChqeueId.HasValue && payment.Chqeue is { Id: > 0 } && payment.ChqeueId != payment.Chqeue.Id)
        {
            return ("METHOD_FOREIGN_KEY_MISMATCH", "A method foreign key does not match its loaded method record.");
        }

        var methodCount = Convert.ToInt32(hasCash) + Convert.ToInt32(hasTransfer) + Convert.ToInt32(hasCheque);
        if (methodCount > 1)
            return ("COMPETING_METHOD_RELATIONSHIPS", "More than one payment-method record is linked.");

        var selectedMethodMatches = payment.TypeOfPayment switch
        {
            TypeOfPayment.Cash => !hasTransfer && !hasCheque,
            TypeOfPayment.BankTransfer => !hasCash && !hasCheque,
            TypeOfPayment.Cheque => !hasCash && !hasTransfer,
            _ => false
        };
        return selectedMethodMatches
            ? null
            : ("METHOD_TYPE_MISMATCH", "The linked method record conflicts with TypeOfPayment.");
    }

    private static bool IsValidJournal(
        PaymentEntity payment,
        Cheque cheque,
        ChequeSettlementJournal journal,
        out (string Code, string Reason) failure)
    {
        if (journal.IsDeleted)
        {
            failure = ("SETTLEMENT_JOURNAL_DELETED", "Deleted journal evidence cannot prove collection.");
            return false;
        }

        if (journal.PaymentId != payment.Id)
        {
            failure = ("SETTLEMENT_PAYMENT_MISMATCH", "The settlement journal references a different Payment.");
            return false;
        }

        if (journal.ChequeId != payment.ChqeueId || journal.ChequeId != cheque.Id)
        {
            failure = ("SETTLEMENT_CHEQUE_MISMATCH", "The settlement journal references a different Cheque.");
            return false;
        }

        if (journal.Amount != payment.Amount || journal.Amount != cheque.Amount)
        {
            failure = ("SETTLEMENT_AMOUNT_MISMATCH", "Payment, Cheque, and settlement amounts do not match.");
            return false;
        }

        if (journal.SettlementType != ChequeSettlementType.Clearance)
        {
            failure = ("SETTLEMENT_TYPE_MISMATCH", "The journal entry is not a clearance posting.");
            return false;
        }

        if (!HasValidSettlementAccount(cheque)
            || journal.BankAccountId != cheque.BankAccountsId
            || journal.BankAccountId != cheque.BankBatch!.BankAccountsId)
        {
            failure = ("SETTLEMENT_ACCOUNT_MISMATCH", "The journal account does not match the authoritative bank batch and Cheque account.");
            return false;
        }

        if (!cheque.DateOfCollect.HasValue
            || journal.SettlementDate.Date != cheque.DateOfCollect.Value.Date)
        {
            failure = ("SETTLEMENT_DATE_MISMATCH", "The journal settlement date conflicts with the Cheque clearance date.");
            return false;
        }

        failure = default;
        return true;
    }

    private static bool IsValidReceivedState(Cheque cheque) =>
        !cheque.DateInsideAccount.HasValue
        && !cheque.DateOfCollect.HasValue
        && !cheque.ReturnedDate.HasValue
        && (!cheque.BankAccountsId.HasValue || cheque.BankAccounts is { IsDeleted: false })
        && !cheque.ChequeBankBatchId.HasValue;

    private static bool HasValidSettlementAccount(Cheque cheque) =>
        cheque.DateInsideAccount.HasValue
        && cheque.BankAccountsId.HasValue
        && cheque.BankAccounts is { IsDeleted: false }
        && cheque.ChequeBankBatchId.HasValue
        && cheque.BankBatch is { IsDeleted: false }
        && cheque.BankBatch.BankAccountsId == cheque.BankAccountsId;

    private static bool IsValidReturnedState(Cheque cheque) =>
        HasValidSettlementAccount(cheque)
        && cheque.ReturnedDate.HasValue
        && !string.IsNullOrWhiteSpace(cheque.ReturnReason)
        && !cheque.DateOfCollect.HasValue;

    private static int Count(IReadOnlyDictionary<int, int> counts, int? chequeId) =>
        chequeId.HasValue && counts.TryGetValue(chequeId.Value, out var count) ? count : 0;

    private static FinancialCollectionEvaluation Outstanding(
        PaymentEntity payment,
        string code,
        string reason,
        bool hasWarning = false) =>
        new(payment.Id, FinancialCollectionStatus.Outstanding, code, reason, HasWarning: hasWarning);

    private static FinancialCollectionEvaluation Awaiting(PaymentEntity payment, string code, string reason) =>
        new(payment.Id, FinancialCollectionStatus.AwaitingChequeClearance, code, reason);

    private static FinancialCollectionEvaluation Collected(
        PaymentEntity payment,
        DateTime? date,
        string code,
        string reason,
        int? journalId = null,
        int? bankAccountId = null,
        bool hasWarning = false) =>
        new(payment.Id, FinancialCollectionStatus.Collected, code, reason, date, journalId, bankAccountId, hasWarning);

    private static FinancialCollectionEvaluation Returned(
        PaymentEntity payment,
        string code,
        string reason) =>
        new(payment.Id, FinancialCollectionStatus.Returned, code, reason);

    private static FinancialCollectionEvaluation Review(PaymentEntity payment, string code, string reason) =>
        new(payment.Id, FinancialCollectionStatus.ReviewRequired, code, reason, HasWarning: true);
}
