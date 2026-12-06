using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Services.Payment;

public sealed record FinancialCollectionEvaluation(
    int PaymentId,
    FinancialCollectionStatus Status,
    string ReasonCode,
    string Reason,
    DateTime? CollectionDate = null,
    int? SettlementJournalId = null,
    int? SettlementBankAccountId = null,
    bool HasWarning = false)
{
    public bool IsCollected => Status == FinancialCollectionStatus.Collected;
}

/// <summary>
/// Fully-loaded evidence used by the pure evaluation path. Counts include only
/// active financial owners, matching the existing cheque ownership checks.
/// </summary>
public sealed record PaymentFinancialCollectionEvidence(
    PaymentEntity Payment,
    IReadOnlyList<ChequeSettlementJournal> SettlementJournals,
    int ActivePaymentChequeLinks = 0,
    int ActiveDepositChequeLinks = 0,
    int ActiveRefundChequeLinks = 0,
    IReadOnlyList<FinancialReconciliationExecution>? ReconciliationExecutions = null,
    IReadOnlyList<BankAccountTransaction>? BankAccountTransactions = null,
    IReadOnlyList<ChequeSettlement>? ChequeSettlements = null);

public interface IPaymentFinancialCollectionEvaluator
{
    FinancialCollectionEvaluation Evaluate(PaymentFinancialCollectionEvidence evidence);

    Task<IReadOnlyDictionary<int, FinancialCollectionEvaluation>> EvaluateManyAsync(
        IReadOnlyCollection<int> paymentIds,
        CancellationToken cancellationToken = default);
}
