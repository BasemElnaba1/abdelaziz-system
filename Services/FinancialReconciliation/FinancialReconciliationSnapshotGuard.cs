using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Payment;

namespace HossamFullAuth.Services.FinancialReconciliation;

internal static class FinancialReconciliationSnapshotGuard
{
    internal static List<string> Compare(
        FinancialReconciliationCase snapshot,
        ReconciliationFinancialFacts? current)
    {
        if (current == null) return ["The source Payment is unavailable or deleted."];
        var reasons = new List<string>();
        if (snapshot.SnapshotPaymentAmount != current.PaymentAmount) reasons.Add("Payment amount changed.");
        if (snapshot.SnapshotPaymentState != current.PaymentState) reasons.Add("Payment State changed.");
        if (snapshot.SnapshotWorkflowGeneration != current.WorkflowGeneration) reasons.Add("WorkflowGeneration changed.");
        if (snapshot.SnapshotChequeId != current.ChequeId) reasons.Add("The linked Cheque changed.");
        if (snapshot.SnapshotChequeAmount != current.ChequeAmount) reasons.Add("Cheque amount changed.");
        if (snapshot.SnapshotChequeStatus != current.ChequeStatus) reasons.Add("Cheque Status changed.");
        if (!snapshot.SnapshotExecutionFactsCaptured) reasons.Add("Execution-critical source facts were not captured.");
        if (snapshot.SnapshotChequeSentToBankDate != current.ChequeSentToBankDate) reasons.Add("Cheque sent-to-bank date changed.");
        if (snapshot.SnapshotChequeCollectedDate != current.ChequeCollectedDate) reasons.Add("Cheque collection date changed.");
        if (snapshot.SnapshotChequeReturnedDate != current.ChequeReturnedDate) reasons.Add("Cheque return date changed.");
        if (!string.Equals(snapshot.SnapshotChequeReturnReason, current.ChequeReturnReason ?? string.Empty,
                StringComparison.Ordinal)) reasons.Add("Cheque return reason changed.");
        if (snapshot.SnapshotChequeBankAccountId != current.ChequeBankAccountId) reasons.Add("Cheque Bank Account changed.");
        if (snapshot.SnapshotChequeBankBatchId != current.ChequeBankBatchId) reasons.Add("Cheque bank batch changed.");
        if (snapshot.SnapshotEvaluatorStatus != current.Evaluation.Status) reasons.Add("Evaluator financial status changed.");
        if (!string.Equals(snapshot.SnapshotEvaluatorReasonCode, current.Evaluation.ReasonCode, StringComparison.Ordinal))
            reasons.Add("Evaluator reason changed.");
        if (snapshot.SnapshotSettlementJournalCount != current.Journals.Count
            || !string.Equals(snapshot.SnapshotSettlementJournalFingerprint, Fingerprint(current.Journals),
                StringComparison.Ordinal))
            reasons.Add("SettlementJournal evidence changed.");
        return reasons;
    }

    internal static string Fingerprint(IReadOnlyList<ReconciliationJournalFact> journals)
    {
        var source = string.Join('|', journals.OrderBy(item => item.Id).Select(item => string.Join(':',
            item.Id,
            item.PaymentId,
            item.ChequeId,
            item.BankAccountId,
            item.Amount.ToString(CultureInfo.InvariantCulture),
            (int)item.SettlementType,
            item.SettlementDate.ToString("O", CultureInfo.InvariantCulture),
            item.IsDeleted)));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)));
    }
}

internal sealed record ReconciliationFinancialFacts(
    int PaymentId,
    decimal PaymentAmount,
    State PaymentState,
    PaymentWorkflowGeneration? WorkflowGeneration,
    int? ChequeId,
    decimal? ChequeAmount,
    ChequeStatus? ChequeStatus,
    DateTime? ChequeReceivedDate,
    DateTime? ChequeSentToBankDate,
    DateTime? ChequeCollectedDate,
    DateTime? ChequeReturnedDate,
    string? ChequeReturnReason,
    int? ChequeBankAccountId,
    int? ChequeBankBatchId,
    FinancialCollectionEvaluation Evaluation,
    IReadOnlyList<ReconciliationJournalFact> Journals);

internal sealed record ReconciliationJournalFact(
    int Id,
    int PaymentId,
    int ChequeId,
    int BankAccountId,
    decimal Amount,
    ChequeSettlementType SettlementType,
    DateTime SettlementDate,
    bool IsDeleted);
