using System.Globalization;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Cheque;
using PaymentTypeEnum = HossamFullAuth.Models.Enums.PaymentType;

namespace HossamFullAuth.ViewModels.UI;

public enum FinancialStatusTone
{
    Neutral,
    Info,
    Success,
    Warning,
    Danger,
    Review
}

/// <summary>
/// Shared, non-persisted presentation for financial statuses. Callers remain
/// responsible for supplying the status determined by the financial workflow.
/// </summary>
public sealed record FinancialStatusBadgeModel(
    string Label,
    FinancialStatusTone Tone,
    string? SupportingText = null,
    string? Class = null)
{
    public string Classes => Tone switch
    {
        FinancialStatusTone.Info => "bg-blue-50 text-blue-700",
        FinancialStatusTone.Success => "bg-emerald-50 text-emerald-700",
        FinancialStatusTone.Warning => "bg-amber-50 text-amber-800",
        FinancialStatusTone.Danger => "bg-red-50 text-red-700",
        FinancialStatusTone.Review => "bg-slate-200 text-slate-700",
        _ => "bg-slate-100 text-slate-700"
    };

    public string PanelClasses => Tone switch
    {
        FinancialStatusTone.Success => "border-emerald-200 bg-emerald-50 text-emerald-900",
        FinancialStatusTone.Warning => "border-amber-200 bg-amber-50 text-amber-900",
        FinancialStatusTone.Danger => "border-red-200 bg-red-50 text-red-900",
        FinancialStatusTone.Info => "border-blue-200 bg-blue-50 text-blue-900",
        _ => "border-slate-200 bg-slate-50 text-slate-900"
    };

    public string TextClasses => Tone switch
    {
        FinancialStatusTone.Info => "text-blue-700",
        FinancialStatusTone.Success => "text-emerald-700",
        FinancialStatusTone.Warning => "text-amber-700",
        FinancialStatusTone.Danger => "text-red-700",
        _ => "text-slate-700"
    };
}

/// <summary>Friendly financial labels and semantic badge mappings for UI use only.</summary>
public static class FinancialUiPresentation
{
    public const string AuthoritativeLedgerDescription =
        "Bank Account Transactions are the authoritative account-movement record.";

    public static string Aed(decimal amount) =>
        $"AED {amount.ToString("N2", CultureInfo.InvariantCulture)}";

    public static decimal? Variance(decimal currentBalance, decimal? reconstructedBalance) =>
        reconstructedBalance.HasValue ? currentBalance - reconstructedBalance.Value : null;

    public static FinancialStatusBadgeModel Payment(
        FinancialCollectionStatus status,
        DateTime dueDate,
        DateTime asOf,
        ChequeStatus? chequeStatus = null) => status == FinancialCollectionStatus.Outstanding
            ? dueDate.Date < asOf.Date
                ? Badge("Overdue", FinancialStatusTone.Danger)
                : Badge("Pending", FinancialStatusTone.Warning)
            : Collection(status, chequeStatus);

    public static FinancialStatusBadgeModel Collection(
        FinancialCollectionStatus status,
        ChequeStatus? chequeStatus = null) => status switch
    {
        FinancialCollectionStatus.Collected => Badge("Collected", FinancialStatusTone.Success),
        FinancialCollectionStatus.AwaitingChequeClearance when chequeStatus == ChequeStatus.Received =>
            Badge("Cheque Received", FinancialStatusTone.Info),
        FinancialCollectionStatus.AwaitingChequeClearance =>
            Badge("Awaiting Bank Clearance", FinancialStatusTone.Info),
        FinancialCollectionStatus.Returned => Badge("Returned", FinancialStatusTone.Danger),
        FinancialCollectionStatus.FrozenLegal => Badge("Frozen (Legal)", FinancialStatusTone.Warning),
        FinancialCollectionStatus.BadDebt => Badge("Bad Debt", FinancialStatusTone.Danger),
        FinancialCollectionStatus.Voided => Badge("Voided", FinancialStatusTone.Neutral),
        FinancialCollectionStatus.ReviewRequired => Badge("Requires Review", FinancialStatusTone.Review),
        _ => Badge("Pending", FinancialStatusTone.Warning)
    };

    public static FinancialStatusBadgeModel Payment(State state, DateTime dueDate, DateTime asOf) => state switch
    {
        State.ClearPayment => Badge("Collected", FinancialStatusTone.Success),
        State.BouncePayment => Badge("Returned", FinancialStatusTone.Danger),
        State.FrozenLegal => Badge("Frozen (Legal)", FinancialStatusTone.Warning),
        State.BadDebt => Badge("Bad Debt", FinancialStatusTone.Danger),
        State.Voided => Badge("Voided", FinancialStatusTone.Neutral),
        State.CasePayment => Badge("Requires Review", FinancialStatusTone.Review),
        _ when dueDate.Date < asOf.Date => Badge("Overdue", FinancialStatusTone.Danger),
        _ => Badge("Pending", FinancialStatusTone.Warning)
    };

    public static FinancialStatusBadgeModel Payment(
        State state,
        TypeOfPayment method,
        DateTime dueDate,
        DateTime asOf,
        ChequeStatus? chequeStatus,
        bool hasReliableChequeWorkflow)
    {
        if (state is State.FrozenLegal or State.BadDebt or State.Voided)
            return Payment(state, dueDate, asOf);

        if (method != TypeOfPayment.Cheque || !chequeStatus.HasValue || !hasReliableChequeWorkflow)
            return Payment(state, dueDate, asOf);

        return (state, chequeStatus.Value) switch
        {
            (State.PendingPayment, ChequeStatus.Received) => Badge("Cheque Received", FinancialStatusTone.Info),
            (State.PendingPayment, ChequeStatus.SentToBank) => Badge("Awaiting Bank Clearance", FinancialStatusTone.Info),
            (State.ClearPayment, ChequeStatus.Withdrawn) => Badge("Collected", FinancialStatusTone.Success),
            (State.ClearPayment, ChequeStatus.Settled) => Badge("Collected", FinancialStatusTone.Success),
            (State.BouncePayment, ChequeStatus.Returned) => Badge("Returned", FinancialStatusTone.Danger),
            _ => Badge("Requires Review", FinancialStatusTone.Review)
        };
    }

    public static FinancialStatusBadgeModel Cheque(ChequeStatus status) => status switch
    {
        ChequeStatus.Received => Badge("Cheque Received", FinancialStatusTone.Info),
        ChequeStatus.SentToBank => Badge("Awaiting Bank Clearance", FinancialStatusTone.Warning),
        ChequeStatus.Withdrawn => Badge("Cleared", FinancialStatusTone.Success),
        ChequeStatus.Returned => Badge("Returned", FinancialStatusTone.Danger),
        ChequeStatus.Settled => Badge("Settled", FinancialStatusTone.Success),
        ChequeStatus.Cancelled => Badge("Cancelled", FinancialStatusTone.Neutral),
        ChequeStatus.HeldForLegal => Badge("Held for Legal", FinancialStatusTone.Warning),
        _ => Badge(status.ToString(), FinancialStatusTone.Neutral)
    };

    public static FinancialStatusBadgeModel ChequeSettlementStatus(ChequeSettlementStatus status) => status switch
    {
        Models.Enums.ChequeSettlementStatus.Cleared => Badge("Cleared / Paid", FinancialStatusTone.Success),
        Models.Enums.ChequeSettlementStatus.Failed => Badge("Bounced / Failed", FinancialStatusTone.Danger),
        _ => Badge("Pending", FinancialStatusTone.Warning)
    };

    public static string ChequeSettlementMethod(ChequeSettlementMethod method) => method switch
    {
        Models.Enums.ChequeSettlementMethod.BankTransfer => "Bank Transfer",
        Models.Enums.ChequeSettlementMethod.Cash => "Cash",
        Models.Enums.ChequeSettlementMethod.ReplacementCheque => "Replacement Cheque",
        Models.Enums.ChequeSettlementMethod.Redeposit => "Re-deposit Same Cheque",
        _ => method.ToString()
    };

    public static FinancialStatusBadgeModel BankBatch(ChequeBankBatchStatus status) => status switch
    {
        ChequeBankBatchStatus.Submitted => Badge("Awaiting Bank Result", FinancialStatusTone.Warning),
        ChequeBankBatchStatus.PartiallyProcessed => Badge("Partially Processed", FinancialStatusTone.Warning),
        ChequeBankBatchStatus.Completed => Badge("Completed", FinancialStatusTone.Success),
        _ => Badge(status.ToString(), FinancialStatusTone.Neutral)
    };

    public static FinancialStatusBadgeModel ReconciliationCase(
        FinancialReconciliationCaseStatus status,
        bool hasExecution = false) => hasExecution || status == FinancialReconciliationCaseStatus.Executed
            ? Badge("Executed", FinancialStatusTone.Success)
            : status switch
            {
                FinancialReconciliationCaseStatus.Draft => Badge("Draft", FinancialStatusTone.Neutral),
                FinancialReconciliationCaseStatus.PendingApproval => Badge("Pending Approval", FinancialStatusTone.Warning),
                FinancialReconciliationCaseStatus.Approved => Badge("Approved — Awaiting Execution", FinancialStatusTone.Warning),
                FinancialReconciliationCaseStatus.Rejected => Badge("Rejected", FinancialStatusTone.Danger),
                FinancialReconciliationCaseStatus.Cancelled => Badge("Cancelled", FinancialStatusTone.Neutral),
                _ => Badge(status.ToString(), FinancialStatusTone.Neutral)
            };

    public static FinancialStatusBadgeModel Integrity(FinancialReconciliationIntegrityStatus status) => status switch
    {
        FinancialReconciliationIntegrityStatus.Healthy => Badge("Healthy", FinancialStatusTone.Success),
        FinancialReconciliationIntegrityStatus.ReviewRequired => Badge("Requires Review", FinancialStatusTone.Warning),
        FinancialReconciliationIntegrityStatus.CriticalConflict => Badge("Critical Conflict", FinancialStatusTone.Danger),
        _ => Badge(status.ToString(), FinancialStatusTone.Neutral)
    };

    public static FinancialStatusBadgeModel LedgerIntegrity(BankAccountLedgerIntegrityStatus status) => status switch
    {
        BankAccountLedgerIntegrityStatus.Healthy => Badge("Healthy", FinancialStatusTone.Success),
        BankAccountLedgerIntegrityStatus.ReviewRequired => Badge("Requires Review", FinancialStatusTone.Warning),
        BankAccountLedgerIntegrityStatus.CriticalConflict => Badge("Critical Conflict", FinancialStatusTone.Danger),
        _ => Badge(status.ToString(), FinancialStatusTone.Neutral)
    };

    public static FinancialStatusBadgeModel TransactionDirection(BankAccountTransactionDirection direction) =>
        direction switch
        {
            BankAccountTransactionDirection.Credit => Badge("Credit", FinancialStatusTone.Success),
            BankAccountTransactionDirection.Debit => Badge("Debit", FinancialStatusTone.Warning),
            _ => Badge(direction.ToString(), FinancialStatusTone.Neutral)
        };

    public static string TransactionType(BankAccountTransactionType type) => type switch
    {
        BankAccountTransactionType.OpeningBalance => "Opening Balance",
        BankAccountTransactionType.CashPaymentReceipt => "Cash Payment Receipt",
        BankAccountTransactionType.TransferPaymentReceipt => "Bank Transfer Receipt",
        BankAccountTransactionType.ChequeClearance => "Cheque Clearance",
        BankAccountTransactionType.ReconciliationChequePosting => "Reconciliation Cheque Posting",
        BankAccountTransactionType.ReturnedChequeTransferSettlement => "Returned Cheque Transfer Settlement",
        BankAccountTransactionType.ReturnedChequeCashSettlement => "Returned Cheque Cash Settlement",
        BankAccountTransactionType.ReplacementChequeClearance => "Replacement Cheque Clearance",
        BankAccountTransactionType.ExpensePayment => "Expense Payment",
        BankAccountTransactionType.ExpenseReversal => "Expense Reversal",
        BankAccountTransactionType.SalaryPayment => "Salary Payment",
        BankAccountTransactionType.InstallmentPayment => "Installment Payment",
        BankAccountTransactionType.InstallmentTransferDebit => "Installment Transfer Debit",
        BankAccountTransactionType.InstallmentTransferCredit => "Installment Transfer Credit",
        _ => type.ToString()
    };

    public static string PaymentMethod(TypeOfPayment method) => method switch
    {
        TypeOfPayment.BankTransfer => "Bank Transfer",
        TypeOfPayment.Cheque => "Cheque",
        _ => "Cash"
    };

    public static string PaymentType(PaymentTypeEnum type) => type switch
    {
        PaymentTypeEnum.RentPayment => "Rent Payment",
        PaymentTypeEnum.VatPayment => "VAT Payment",
        _ => type.ToString()
    };

    public static string ChequeLabel(ChequeStatus? status) => status.HasValue
        ? Cheque(status.Value).Label
        : "—";

    public static string CollectionLabel(FinancialCollectionStatus? status) => status switch
    {
        FinancialCollectionStatus.AwaitingChequeClearance => "Awaiting Bank Clearance",
        FinancialCollectionStatus.ReviewRequired => "Requires Review",
        FinancialCollectionStatus.FrozenLegal => "Frozen (Legal)",
        FinancialCollectionStatus.BadDebt => "Bad Debt",
        FinancialCollectionStatus.Voided => "Voided",
        null => "—",
        _ => status.ToString()!
    };

    public static string CollectionLabel(string? status) => status switch
    {
        "AwaitingChequeClearance" => "Awaiting Bank Clearance",
        "ReviewRequired" => "Requires Review",
        "FrozenLegal" => "Frozen (Legal)",
        "BadDebt" => "Bad Debt",
        "Voided" => "Voided",
        null or "" => "—",
        _ => status
    };

    private static FinancialStatusBadgeModel Badge(string label, FinancialStatusTone tone) => new(label, tone);
}
