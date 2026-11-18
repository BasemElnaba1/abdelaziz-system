using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Payment;

public sealed class PaymentReviewReasonRow
{
    public int PaymentId { get; set; }
    public string ReasonCode { get; set; } = "";
}

public static class PaymentReviewReasonQuery
{
    // Used only for records already classified ReviewRequired by PaymentCollectionQuery.
    public static IQueryable<PaymentReviewReasonRow> Build(AppDbContext db)
    {
        var evidence = db.Payments.AsNoTracking().Select(p => new
        {
            P = p,
            Journals = db.ChequeSettlementJournals.Count(j => j.PaymentId == p.Id || p.ChqeueId.HasValue && j.ChequeId == p.ChqeueId),
            Executions = db.FinancialReconciliationExecutions.Any(e => !e.IsDeleted && e.PaymentId == p.Id),
            J = db.ChequeSettlementJournals.Where(j => j.PaymentId == p.Id || p.ChqeueId.HasValue && j.ChequeId == p.ChqeueId).OrderBy(j => j.Id).FirstOrDefault(),
            Exclusive = db.Payments.Count(other => !other.IsDeleted && other.ChqeueId == p.ChqeueId) == 1
                && !db.Deposits.Any(d => !d.IsDeleted && d.ChequeId == p.ChqeueId)
                && !db.Refunds.Any(r => !r.IsDeleted && r.ChqeueId == p.ChqeueId),
            AccountValid = p.Chqeue != null && p.Chqeue.DateInsideAccount.HasValue
                && p.Chqeue.BankAccounts != null && !p.Chqeue.BankAccounts.IsDeleted
                && p.Chqeue.BankBatch != null && !p.Chqeue.BankBatch.IsDeleted
                && p.Chqeue.BankBatch.BankAccountsId == p.Chqeue.BankAccountsId
        });
        return evidence.Select(x => new PaymentReviewReasonRow
        {
            PaymentId = x.P.Id,
            ReasonCode = x.P.IsDeleted ? "PAYMENT_DELETED"
                : x.P.State == State.CasePayment ? "CASE_PAYMENT_REQUIRES_REVIEW"
                : x.P.WorkflowGeneration.HasValue && x.P.WorkflowGeneration != PaymentWorkflowGeneration.V2 ? "UNKNOWN_WORKFLOW_GENERATION"
                : x.P.CashId.HasValue && x.P.Cash == null || x.P.TransferId.HasValue && x.P.Transfer == null || x.P.ChqeueId.HasValue && x.P.Chqeue == null ? "MISSING_METHOD_RELATIONSHIP"
                : (x.P.CashId.HasValue ? 1 : 0) + (x.P.TransferId.HasValue ? 1 : 0) + (x.P.ChqeueId.HasValue ? 1 : 0) > 1 ? "COMPETING_METHOD_RELATIONSHIPS"
                : !(x.P.TypeOfPayment == TypeOfPayment.Cash && !x.P.TransferId.HasValue && !x.P.ChqeueId.HasValue
                    || x.P.TypeOfPayment == TypeOfPayment.BankTransfer && !x.P.CashId.HasValue && !x.P.ChqeueId.HasValue
                    || x.P.TypeOfPayment == TypeOfPayment.Cheque && !x.P.CashId.HasValue && !x.P.TransferId.HasValue) ? "METHOD_TYPE_MISMATCH"
                : x.Executions ? x.P.WorkflowGeneration.HasValue ? "RECONCILIATION_EXECUTION_ON_V2" : "RECONCILIATION_EXECUTION_INVALID"
                : x.P.TypeOfPayment == TypeOfPayment.Cash ? x.Journals > 0 ? "UNEXPECTED_CHEQUE_JOURNAL" : x.P.State != State.ClearPayment ? "INVALID_CASH_STATE"
                    : x.P.Cash == null || x.P.Cash.IsDeleted || x.P.Cash.Amount != x.P.Amount ? "INVALID_CASH_EVIDENCE" : "CASH_LEDGER_MISSING"
                : x.P.TypeOfPayment == TypeOfPayment.BankTransfer ? x.Journals > 0 ? "UNEXPECTED_CHEQUE_JOURNAL" : x.P.State != State.ClearPayment ? "INVALID_TRANSFER_STATE"
                    : x.P.Transfer == null || x.P.Transfer.IsDeleted || x.P.Transfer.Amount != x.P.Amount ? "INVALID_TRANSFER_EVIDENCE" : "TRANSFER_LEDGER_MISSING"
                : x.P.WorkflowGeneration != PaymentWorkflowGeneration.V2 ? "LEGACY_CHEQUE_AMBIGUOUS"
                : x.P.Chqeue == null && !x.P.ChqeueId.HasValue ? x.Journals > 0 ? "JOURNAL_WITHOUT_CHEQUE" : "MISSING_CHEQUE"
                : x.P.Chqeue!.IsDeleted ? "CHEQUE_DELETED"
                : x.P.Chqeue.Amount != x.P.Amount ? "CHEQUE_AMOUNT_MISMATCH"
                : !x.Exclusive ? "MULTIPLE_CHEQUE_OWNERSHIP"
                : x.Journals > 1 ? "DUPLICATE_SETTLEMENT_JOURNAL"
                : x.J != null && x.J.IsDeleted ? "SETTLEMENT_JOURNAL_DELETED"
                : x.J != null && x.J.PaymentId != x.P.Id ? "SETTLEMENT_PAYMENT_MISMATCH"
                : x.J != null && x.J.ChequeId != x.P.ChqeueId ? "SETTLEMENT_CHEQUE_MISMATCH"
                : x.J != null && x.J.Amount != x.P.Amount ? "SETTLEMENT_AMOUNT_MISMATCH"
                : x.J != null && x.J.SettlementType != ChequeSettlementType.Clearance ? "SETTLEMENT_TYPE_MISMATCH"
                : x.J != null && (!x.AccountValid || x.J.BankAccountId != x.P.Chqeue.BankAccountsId || x.J.BankAccountId != x.P.Chqeue.BankBatch!.BankAccountsId) ? "SETTLEMENT_ACCOUNT_MISMATCH"
                : x.J != null && (!x.P.Chqeue.DateOfCollect.HasValue || x.J.SettlementDate.Date != x.P.Chqeue.DateOfCollect.Value.Date) ? "SETTLEMENT_DATE_MISMATCH"
                : x.J != null && x.J.RequiresBankAccountTransaction && db.BankAccountTransactions.Count(t => t.PaymentId == x.P.Id
                    && t.TransactionType == BankAccountTransactionType.ChequeClearance && t.ChequeId == x.P.ChqeueId && t.ChequeSettlementJournalId == x.J.Id
                    && t.BankAccountId == x.J.BankAccountId && t.Amount == x.J.Amount && t.Direction == BankAccountTransactionDirection.Credit
                    && t.TransactionDate.Date == x.J.SettlementDate.Date && !t.FinancialReconciliationExecutionId.HasValue) != 1 ? "CHEQUE_LEDGER_MISSING"
                : "INVALID_CHEQUE_LIFECYCLE"
        });
    }
}
