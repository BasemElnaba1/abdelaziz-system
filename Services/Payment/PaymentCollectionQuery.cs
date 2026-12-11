using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Payment;

public sealed class PaymentCollectionRow
{
    public int PaymentId { get; set; }
    public FinancialCollectionStatus Status { get; set; }
    public DateTime? CollectionDate { get; set; }
}

/// <summary>Database projection of collection evidence for list filters and aggregate totals.
/// The authoritative evaluator still supplies each displayed payment's presentation.</summary>
public static class PaymentCollectionQuery
{
    public static IQueryable<PaymentCollectionRow> Build(AppDbContext db)
    {
        var evidence = db.Payments.AsNoTracking().Select(p => new
        {
            P = p,
            Integrity = !p.IsDeleted && p.State != State.CasePayment
                && (!p.WorkflowGeneration.HasValue || p.WorkflowGeneration == PaymentWorkflowGeneration.V2)
                && (!p.CashId.HasValue || p.Cash != null)
                && (!p.TransferId.HasValue || p.Transfer != null)
                && (!p.ChqeueId.HasValue || p.Chqeue != null)
                && (p.TypeOfPayment == TypeOfPayment.Cash && !p.TransferId.HasValue && !p.ChqeueId.HasValue
                    || p.TypeOfPayment == TypeOfPayment.BankTransfer && !p.CashId.HasValue && !p.ChqeueId.HasValue
                    || p.TypeOfPayment == TypeOfPayment.Cheque && !p.CashId.HasValue && !p.TransferId.HasValue),
            Journals = db.ChequeSettlementJournals.Count(j => j.PaymentId == p.Id || p.ChqeueId.HasValue && j.ChequeId == p.ChqeueId),
            Executions = db.FinancialReconciliationExecutions.Count(e => !e.IsDeleted && e.PaymentId == p.Id),
            AccountValid = p.Chqeue != null && p.Chqeue.DateInsideAccount.HasValue
                && p.Chqeue.BankAccounts != null && !p.Chqeue.BankAccounts.IsDeleted
                && p.Chqeue.BankBatch != null && !p.Chqeue.BankBatch.IsDeleted
                && p.Chqeue.BankBatch.BankAccountsId == p.Chqeue.BankAccountsId,
            ExclusiveCheque = p.Chqeue != null && !p.Chqeue.IsDeleted && p.Chqeue.Amount == p.Amount
                && db.Payments.Count(other => !other.IsDeleted && other.ChqeueId == p.ChqeueId) == 1
                && !db.Deposits.Any(d => !d.IsDeleted && d.ChequeId == p.ChqeueId)
                && !db.Refunds.Any(r => !r.IsDeleted && r.ChqeueId == p.ChqeueId),
            CashLedger = p.Cash != null && (!p.Cash.RequiresBankAccountTransaction
                || db.BankAccountTransactions.Count(t => t.PaymentId == p.Id && t.TransactionType == BankAccountTransactionType.CashPaymentReceipt
                    && t.Amount == p.Amount && t.Direction == BankAccountTransactionDirection.Credit && t.CashId == p.CashId
                    && t.TransactionDate.Date == p.Cash.ReceivedDate.Date) == 1),
            TransferLedger = p.Transfer != null && (!p.Transfer.RequiresBankAccountTransaction
                || db.BankAccountTransactions.Count(t => t.PaymentId == p.Id && t.TransactionType == BankAccountTransactionType.TransferPaymentReceipt
                    && t.Amount == p.Amount && t.Direction == BankAccountTransactionDirection.Credit && t.TransferId == p.TransferId
                    && (!p.Transfer.DateOfCollect.HasValue || t.TransactionDate.Date == p.Transfer.DateOfCollect.Value.Date)) == 1),
            ValidJournal = db.ChequeSettlementJournals.Any(j => !j.IsDeleted && j.PaymentId == p.Id && j.ChequeId == p.ChqeueId
                && j.Amount == p.Amount && j.SettlementType == ChequeSettlementType.Clearance
                && j.BankAccountId == p.Chqeue!.BankAccountsId && j.BankAccountId == p.Chqeue.BankBatch!.BankAccountsId
                && p.Chqeue.DateOfCollect.HasValue && j.SettlementDate.Date == p.Chqeue.DateOfCollect.Value.Date
                && (!j.RequiresBankAccountTransaction || db.BankAccountTransactions.Count(t => t.PaymentId == p.Id
                    && t.TransactionType == BankAccountTransactionType.ChequeClearance && t.ChequeId == p.ChqeueId
                    && t.ChequeSettlementJournalId == j.Id && t.BankAccountId == j.BankAccountId && t.Amount == j.Amount
                    && t.Direction == BankAccountTransactionDirection.Credit && t.TransactionDate.Date == j.SettlementDate.Date
                    && !t.FinancialReconciliationExecutionId.HasValue) == 1))
        });
        var normal = evidence.Select(x => new
        {
            x.P,
            Valid = x.Integrity && x.Executions == 0,
            Outstanding = x.Journals == 0 && x.P.State == State.PendingPayment && !x.P.CashId.HasValue && !x.P.TransferId.HasValue && !x.P.ChqeueId.HasValue,
            CashCollected = x.Journals == 0 && x.P.State == State.ClearPayment && x.P.TypeOfPayment == TypeOfPayment.Cash
                && x.P.Cash != null && !x.P.Cash.IsDeleted && x.P.Cash.Amount == x.P.Amount && x.CashLedger,
            TransferCollected = x.Journals == 0 && x.P.State == State.ClearPayment && x.P.TypeOfPayment == TypeOfPayment.BankTransfer
                && x.P.Transfer != null && !x.P.Transfer.IsDeleted && x.P.Transfer.Amount == x.P.Amount && x.TransferLedger,
            Awaiting = x.P.TypeOfPayment == TypeOfPayment.Cheque && x.P.WorkflowGeneration == PaymentWorkflowGeneration.V2 && x.ExclusiveCheque
                && x.Journals == 0 && x.P.State == State.PendingPayment
                && (x.P.Chqeue!.Status == ChequeStatus.SentToBank && x.AccountValid
                    || x.P.Chqeue.Status == ChequeStatus.Received && !x.P.Chqeue.DateInsideAccount.HasValue
                    && !x.P.Chqeue.DateOfCollect.HasValue && !x.P.Chqeue.ReturnedDate.HasValue
                    && (!x.P.Chqeue.BankAccountsId.HasValue || (x.P.Chqeue.BankAccounts != null && !x.P.Chqeue.BankAccounts.IsDeleted)) && !x.P.Chqeue.ChequeBankBatchId.HasValue),
            ChequeCollected = x.P.TypeOfPayment == TypeOfPayment.Cheque && x.P.WorkflowGeneration == PaymentWorkflowGeneration.V2 && x.ExclusiveCheque
                && x.Journals == 1 && x.ValidJournal && x.AccountValid && x.P.State == State.ClearPayment && x.P.Chqeue!.Status == ChequeStatus.Withdrawn,
            Returned = x.P.TypeOfPayment == TypeOfPayment.Cheque && x.P.WorkflowGeneration == PaymentWorkflowGeneration.V2 && x.ExclusiveCheque
                && x.Journals == 0 && x.AccountValid && x.P.State == State.BouncePayment && x.P.Chqeue!.Status == ChequeStatus.Returned
                && x.P.Chqeue.ReturnedDate.HasValue && x.P.Chqeue.ReturnReason.Trim() != "" && !x.P.Chqeue.DateOfCollect.HasValue,
            SettledAfterReturn = x.P.TypeOfPayment == TypeOfPayment.Cheque && x.P.WorkflowGeneration == PaymentWorkflowGeneration.V2 && x.ExclusiveCheque
                && x.Journals == 0 && x.AccountValid && x.P.State == State.ClearPayment && x.P.Chqeue!.Status == ChequeStatus.Settled
                && x.P.Chqeue.ReturnedDate.HasValue && x.P.Chqeue.ReturnReason.Trim() != ""
                && db.ChequeSettlements.Any(s => !s.IsDeleted && s.ChequeId == x.P.ChqeueId && s.Status == ChequeSettlementStatus.Cleared && s.Method != ChequeSettlementMethod.Redeposit)
                && (db.ChequeSettlements
                        .Where(s => !s.IsDeleted && s.ChequeId == x.P.ChqeueId && s.Status == ChequeSettlementStatus.Cleared && s.Method != ChequeSettlementMethod.Redeposit)
                        .Sum(s => (double?)s.Amount) ?? 0.0) >= (double)(x.P.Chqeue.Amount + x.P.Chqeue.BounceFee) - 0.001
                && !db.ChequeSettlements.Any(s => !s.IsDeleted && s.ChequeId == x.P.ChqeueId
                    && s.Status == ChequeSettlementStatus.Cleared && s.Method != ChequeSettlementMethod.Redeposit
                    && s.RequiresBankAccountTransaction
                    && db.BankAccountTransactions.Count(t => t.ChequeSettlementId == s.Id
                        && t.BankAccountId == s.TargetBankAccountId
                        && t.Amount == s.Amount
                        && t.Direction == BankAccountTransactionDirection.Credit) != 1),
            SettledAfterReturnDate = db.ChequeSettlements
                .Where(s => !s.IsDeleted && s.ChequeId == x.P.ChqeueId && s.Status == ChequeSettlementStatus.Cleared && s.Method != ChequeSettlementMethod.Redeposit)
                .Select(s => (DateTime?)(s.ClearedDate ?? s.PaymentDate))
                .Max()
        }).Select(x => new PaymentCollectionRow { PaymentId = x.P.Id, Status = 
            x.P.IsDeleted ? FinancialCollectionStatus.ReviewRequired
            : x.P.State == State.FrozenLegal ? FinancialCollectionStatus.FrozenLegal
            : x.P.State == State.BadDebt ? FinancialCollectionStatus.BadDebt
            : x.P.State == State.Voided ? FinancialCollectionStatus.Voided
            : !x.Valid ? FinancialCollectionStatus.ReviewRequired : x.Outstanding ? FinancialCollectionStatus.Outstanding
            : x.CashCollected || x.TransferCollected || x.ChequeCollected || x.SettledAfterReturn ? FinancialCollectionStatus.Collected
            : x.Awaiting ? FinancialCollectionStatus.AwaitingChequeClearance : x.Returned ? FinancialCollectionStatus.Returned : FinancialCollectionStatus.ReviewRequired, CollectionDate = 
            x.Valid && x.CashCollected ? (DateTime?)x.P.Cash!.ReceivedDate : x.Valid && x.TransferCollected ? x.P.Transfer!.DateOfCollect
            : x.Valid && x.ChequeCollected ? x.P.Chqeue!.DateOfCollect
            : x.Valid && x.SettledAfterReturn ? x.SettledAfterReturnDate : null });

        var reconciled = from x in evidence
                         from e in db.FinancialReconciliationExecutions
                         where x.Integrity && x.Executions == 1 && !x.P.WorkflowGeneration.HasValue && x.P.TypeOfPayment == TypeOfPayment.Cheque
                            && x.P.State != State.FrozenLegal && x.P.State != State.BadDebt && x.P.State != State.Voided
                            && !e.IsDeleted && e.PaymentId == x.P.Id && !e.ReconciliationCase.IsDeleted
                            && e.ReconciliationCase.Status == FinancialReconciliationCaseStatus.Executed
                            && e.ReconciliationCase.PaymentId == x.P.Id && e.Decision == e.ReconciliationCase.ProposedDecision && e.Amount == x.P.Amount
                         select new
                         {
                             x.P, E = e, x.Journals,
                             Matching = x.P.Chqeue != null && !x.P.Chqeue.IsDeleted && e.ChequeId == x.P.ChqeueId
                                && e.ReconciliationCase.ChequeId == x.P.ChqeueId && x.P.Chqeue.Amount == x.P.Amount,
                             Cleared = x.P.State == State.ClearPayment && x.P.Chqeue!.Status == ChequeStatus.Withdrawn
                                && e.ConfirmedSettlementDate.HasValue && x.P.Chqeue.DateOfCollect.HasValue
                                && x.P.Chqeue.DateOfCollect.Value.Date == e.ConfirmedSettlementDate.Value.Date
                                && e.ReconciliationCase.ProposedSettlementDate.HasValue
                                && e.ReconciliationCase.ProposedSettlementDate.Value.Date == e.ConfirmedSettlementDate.Value.Date
                                && e.BankAccountId.HasValue && x.P.Chqeue.BankAccountsId == e.BankAccountId,
                             Posted = db.ChequeSettlementJournals.Any(j => !j.IsDeleted && e.SettlementJournalId == j.Id
                                && j.PaymentId == x.P.Id && j.ChequeId == x.P.ChqeueId && j.BankAccountId == e.BankAccountId
                                && j.Amount == e.Amount && j.SettlementType == ChequeSettlementType.Clearance
                                && j.SettlementDate.Date == e.ConfirmedSettlementDate!.Value.Date
                                && e.BankBalanceBefore.HasValue && e.BankBalanceAfter == e.BankBalanceBefore + e.Amount
                                && (!j.RequiresBankAccountTransaction || db.BankAccountTransactions.Count(t => t.PaymentId == x.P.Id
                                    && t.TransactionType == BankAccountTransactionType.ReconciliationChequePosting
                                    && t.FinancialReconciliationExecutionId == e.Id && t.ChequeSettlementJournalId == j.Id
                                    && t.ChequeId == e.ChequeId && t.BankAccountId == e.BankAccountId
                                    && t.Direction == BankAccountTransactionDirection.Credit && t.Amount == e.Amount
                                    && t.BalanceBefore == e.BankBalanceBefore && t.BalanceAfter == e.BankBalanceAfter
                                    && t.TransactionDate.Date == e.ConfirmedSettlementDate.Value.Date) == 1)),
                             HasPosting = db.BankAccountTransactions.Any(t => t.PaymentId == x.P.Id && t.FinancialReconciliationExecutionId == e.Id)
                         };
        var outcomes = reconciled.Select(x => new PaymentCollectionRow { PaymentId = x.P.Id, Status = 
            x.Matching && x.Cleared && (x.E.FinancialOutcome == FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted
                && x.E.Decision == FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted && x.Journals == 0 && !x.HasPosting
                || x.E.FinancialOutcome == FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation
                && x.E.Decision == FinancialReconciliationDecision.ConfirmClearanceRequiresPosting && x.Journals == 1 && x.Posted)
                ? FinancialCollectionStatus.Collected
            : x.Matching && x.Journals == 0 && x.E.FinancialOutcome == FinancialReconciliationOutcome.ConfirmedReturned
                && x.E.Decision == FinancialReconciliationDecision.ConfirmChequeReturned && x.P.State == State.BouncePayment
                && x.P.Chqeue!.Status == ChequeStatus.Returned && x.E.ConfirmedReturnDate.HasValue
                && x.P.Chqeue.ReturnedDate.HasValue && x.P.Chqeue.ReturnedDate.Value.Date == x.E.ConfirmedReturnDate.Value.Date
                && x.E.ReconciliationCase.ProposedReturnDate.HasValue && x.E.ReconciliationCase.ProposedReturnDate.Value.Date == x.E.ConfirmedReturnDate.Value.Date
                && x.E.ConfirmedReturnReason.Trim() != "" && x.P.Chqeue.ReturnReason == x.E.ConfirmedReturnReason ? FinancialCollectionStatus.Returned
            : x.Journals == 0 && x.E.FinancialOutcome == FinancialReconciliationOutcome.PlaceholderRemovedNoCollection
                && x.E.Decision == FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists && x.P.State == State.PendingPayment
                && !x.P.ChqeueId.HasValue && x.E.ChequeId.HasValue && x.E.ReconciliationCase.ChequeId == x.E.ChequeId
                && x.E.ReconciliationCase.SnapshotChequeId == x.E.ChequeId ? FinancialCollectionStatus.Outstanding : FinancialCollectionStatus.ReviewRequired, CollectionDate = 
            x.E.ConfirmedSettlementDate });
        return from n in normal
               join r in outcomes on n.PaymentId equals r.PaymentId into matches
               from r in matches.DefaultIfEmpty()
               select new PaymentCollectionRow { PaymentId = n.PaymentId, Status =  (int?)r.PaymentId == null ? n.Status : r.Status, CollectionDate = 
                   (int?)r.PaymentId == null ? n.CollectionDate : r.Status == FinancialCollectionStatus.Collected ? r.CollectionDate : null };
    }
}
