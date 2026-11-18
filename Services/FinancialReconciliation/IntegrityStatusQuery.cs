using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Payment;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.FinancialReconciliation;

public sealed class IntegrityStatusRow
{
    public int ExecutionId { get; set; }
    public FinancialReconciliationIntegrityStatus Status { get; set; }
}

/// <summary>Read-only SQL classification for paging the integrity audit. Detailed issues
/// continue to come from FinancialReconciliationIntegrityEvaluator for the selected page.</summary>
public static class IntegrityStatusQuery
{
    public static IQueryable<IntegrityStatusRow> Build(AppDbContext db)
    {
        var evidence = db.FinancialReconciliationExecutions.AsNoTracking().Select(e => new
        {
            E = e,
            Collected = e.FinancialOutcome == FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted || e.FinancialOutcome == FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation,
            Posted = e.FinancialOutcome == FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation,
            Returned = e.FinancialOutcome == FinancialReconciliationOutcome.ConfirmedReturned,
            Placeholder = e.FinancialOutcome == FinancialReconciliationOutcome.PlaceholderRemovedNoCollection,
            Journals = db.ChequeSettlementJournals.Count(j => j.PaymentId == e.PaymentId || e.ChequeId.HasValue && j.ChequeId == e.ChequeId || e.SettlementJournalId.HasValue && j.Id == e.SettlementJournalId),
            ActiveJournals = db.ChequeSettlementJournals.Count(j => !j.IsDeleted && (j.PaymentId == e.PaymentId || e.ChequeId.HasValue && j.ChequeId == e.ChequeId || e.SettlementJournalId.HasValue && j.Id == e.SettlementJournalId)),
            J = db.ChequeSettlementJournals.FirstOrDefault(j => j.Id == e.SettlementJournalId),
            FirstJournalDuplicate = db.ChequeSettlementJournals.Where(j => j.PaymentId == e.PaymentId || e.ChequeId.HasValue && j.ChequeId == e.ChequeId || e.SettlementJournalId.HasValue && j.Id == e.SettlementJournalId)
                .OrderBy(j => j.Id).Select(j => !j.IsDeleted && j.PaymentId == e.PaymentId && j.ChequeId == e.ChequeId && j.BankAccountId == e.BankAccountId && j.Amount == e.Amount && j.SettlementDate.Date == e.ConfirmedSettlementDate!.Value.Date).FirstOrDefault(),
            LedgerCount = db.BankAccountTransactions.Count(t => t.FinancialReconciliationExecutionId == e.Id || e.SettlementJournalId.HasValue && t.ChequeSettlementJournalId == e.SettlementJournalId),
            LedgerMatches = db.BankAccountTransactions.Any(t => (t.FinancialReconciliationExecutionId == e.Id || e.SettlementJournalId.HasValue && t.ChequeSettlementJournalId == e.SettlementJournalId)
                && t.TransactionType == BankAccountTransactionType.ReconciliationChequePosting && t.Direction == BankAccountTransactionDirection.Credit
                && t.BankAccountId == e.BankAccountId && t.PaymentId == e.PaymentId && t.ChequeId == e.ChequeId
                && t.ChequeSettlementJournalId == e.SettlementJournalId && t.Amount == e.Amount && t.BalanceBefore == e.BankBalanceBefore
                && t.BalanceAfter == e.BankBalanceAfter && t.TransactionDate.Date == e.ConfirmedSettlementDate!.Value.Date),
            ClearEvidence = db.FinancialReconciliationEvidence.Any(v => v.ReconciliationCaseId == e.FinancialReconciliationCaseId && !v.IsDeleted
                && (v.EvidenceType == FinancialReconciliationEvidenceType.BankStatement || v.EvidenceType == FinancialReconciliationEvidenceType.BankReceipt
                    || v.EvidenceType == FinancialReconciliationEvidenceType.CollectionProof || v.EvidenceType == FinancialReconciliationEvidenceType.AccountantConfirmation)),
            ReturnEvidence = db.FinancialReconciliationEvidence.Any(v => v.ReconciliationCaseId == e.FinancialReconciliationCaseId && !v.IsDeleted
                && (v.EvidenceType == FinancialReconciliationEvidenceType.ReturnDocument || v.EvidenceType == FinancialReconciliationEvidenceType.BankStatement)),
            DuplicateExecution = db.FinancialReconciliationExecutions.Count(other => other.FinancialReconciliationCaseId == e.FinancialReconciliationCaseId) != 1
        });
        var checks = evidence.Select(x => new
        {
            x.E,
            Critical = x.DuplicateExecution || x.E.IsDeleted || x.E.ReconciliationCase == null || x.E.ReconciliationCase.IsDeleted
                || x.E.ReconciliationCase.Status != FinancialReconciliationCaseStatus.Executed
                || x.E.PaymentId != x.E.ReconciliationCase.PaymentId || x.E.ChequeId != x.E.ReconciliationCase.ChequeId
                || x.E.Decision != x.E.ReconciliationCase.ProposedDecision
                || !(x.E.Decision == FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted && x.E.FinancialOutcome == FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted
                    || x.E.Decision == FinancialReconciliationDecision.ConfirmClearanceRequiresPosting && x.Posted
                    || x.E.Decision == FinancialReconciliationDecision.ConfirmChequeReturned && x.Returned
                    || x.E.Decision == FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists && x.Placeholder)
                || !x.E.ReconciliationCase.SnapshotExecutionFactsCaptured || x.E.PaymentStateBefore != x.E.ReconciliationCase.SnapshotPaymentState
                || x.E.ChequeStatusBefore != x.E.ReconciliationCase.SnapshotChequeStatus || x.E.ChequeId != x.E.ReconciliationCase.SnapshotChequeId
                || x.E.Payment == null || x.E.Payment.IsDeleted || x.E.Payment.WorkflowGeneration.HasValue
                || x.E.Payment.Amount != x.E.Amount || x.E.ReconciliationCase.SnapshotPaymentAmount != x.E.Amount
                || x.E.Cheque == null || x.E.Cheque.IsDeleted
                || !x.Placeholder && (x.E.Payment.ChqeueId != x.E.ChequeId || x.E.Cheque.Amount != x.E.Amount)
                || x.Collected && (!x.E.BankAccountId.HasValue || x.E.BankAccount == null
                    || x.E.PaymentStateAfter != State.ClearPayment || x.E.ChequeStatusAfter != ChequeStatus.Withdrawn
                    || x.E.BankAccountId != x.E.ReconciliationCase.ProposedBankAccountId
                    || (DateTime?)x.E.ConfirmedSettlementDate!.Value.Date != (DateTime?)x.E.ReconciliationCase.ProposedSettlementDate!.Value.Date
                    || (DateTime?)x.E.Cheque!.DateOfCollect!.Value.Date != (DateTime?)x.E.ConfirmedSettlementDate!.Value.Date || !x.ClearEvidence)
                || x.E.FinancialOutcome == FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted
                    && (x.E.ReconciliationCase.PostingKnowledge != FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted
                        || x.E.SettlementJournalId.HasValue || x.E.BankBalanceBefore.HasValue || x.E.BankBalanceAfter.HasValue
                        || x.E.Cheque!.BankAccountsId != x.E.BankAccountId || x.FirstJournalDuplicate)
                || x.Posted && (x.E.ReconciliationCase.PostingKnowledge != FinancialReconciliationPostingKnowledge.ConfirmedNotPosted
                    || x.J == null || x.J.IsDeleted || x.J.PaymentId != x.E.PaymentId || x.J.ChequeId != x.E.ChequeId
                    || x.J.Amount != x.E.Amount || x.J.SettlementType != ChequeSettlementType.Clearance || x.ActiveJournals != 1
                    || x.J.BankAccountId != x.E.BankAccountId || (DateTime?)x.J.SettlementDate.Date != (DateTime?)x.E.ConfirmedSettlementDate!.Value.Date
                    || !x.E.BankBalanceBefore.HasValue || !x.E.BankBalanceAfter.HasValue || x.E.BankBalanceAfter - x.E.BankBalanceBefore != x.E.Amount)
                || x.Returned && (x.E.ReconciliationCase.PostingKnowledge == FinancialReconciliationPostingKnowledge.Unknown
                    || x.E.ReconciliationCase.PostingKnowledge == FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted
                    || (DateTime?)x.E.ConfirmedReturnDate!.Value.Date != (DateTime?)x.E.ReconciliationCase.ProposedReturnDate!.Value.Date
                    || (DateTime?)x.E.Cheque!.ReturnedDate!.Value.Date != (DateTime?)x.E.ConfirmedReturnDate!.Value.Date
                    || x.E.ConfirmedReturnReason != x.E.ReconciliationCase.ProposedReturnReason || x.E.Cheque!.ReturnReason != x.E.ConfirmedReturnReason
                    || !x.ReturnEvidence)
                || x.Placeholder && x.E.ReconciliationCase.PostingKnowledge != FinancialReconciliationPostingKnowledge.NotApplicable
                || (x.Returned || x.Placeholder) && (x.E.BankAccountId.HasValue || x.E.SettlementJournalId.HasValue || x.E.BankBalanceBefore.HasValue || x.E.BankBalanceAfter.HasValue || x.Journals > 0)
                || !x.Posted && x.LedgerCount > 0
                || x.Posted && (x.J != null && x.J.RequiresBankAccountTransaction || x.LedgerCount > 0) && (x.LedgerCount != 1 || !x.LedgerMatches),
            Review = x.Collected && (x.E.Payment.State != State.ClearPayment || x.E.Cheque!.Status != ChequeStatus.Withdrawn)
                || x.E.FinancialOutcome == FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted && x.Journals > 0 && !x.FirstJournalDuplicate
                || x.Returned && (x.E.Payment.State != State.BouncePayment || x.E.Cheque!.Status != ChequeStatus.Returned)
                || x.Placeholder && (x.E.Payment.State != State.PendingPayment || x.E.Payment.TypeOfPayment != TypeOfPayment.Cheque || x.E.Payment.ChqeueId.HasValue)
        });
        var financial = PaymentCollectionQuery.Build(db);
        return checks.Select(x => new IntegrityStatusRow
        {
            ExecutionId = x.E.Id,
            Status = x.Critical ? FinancialReconciliationIntegrityStatus.CriticalConflict : x.Review ? FinancialReconciliationIntegrityStatus.ReviewRequired
                : !financial.Any(p => p.PaymentId == x.E.PaymentId && p.Status ==
                    (x.E.FinancialOutcome == FinancialReconciliationOutcome.ConfirmedReturned ? FinancialCollectionStatus.Returned
                        : x.E.FinancialOutcome == FinancialReconciliationOutcome.PlaceholderRemovedNoCollection ? FinancialCollectionStatus.Outstanding : FinancialCollectionStatus.Collected))
                    ? FinancialReconciliationIntegrityStatus.CriticalConflict : FinancialReconciliationIntegrityStatus.Healthy
        });
    }
}
