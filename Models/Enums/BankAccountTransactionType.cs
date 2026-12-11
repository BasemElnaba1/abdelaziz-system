namespace HossamFullAuth.Models.Enums;

public enum BankAccountTransactionType
{
    OpeningBalance = 1,
    CashPaymentReceipt = 10,
    TransferPaymentReceipt = 11,
    ChequeClearance = 12,
    ReconciliationChequePosting = 13,
    ReturnedChequeTransferSettlement = 14,
    ReturnedChequeCashSettlement = 15,
    ReplacementChequeClearance = 16,
    InstallmentTransactionReceipt = 17,
    ExpensePayment = 20,
    ExpenseReversal = 21,
    SalaryPayment = 30,
    InstallmentPayment = 40,
    InstallmentTransferDebit = 41,
    InstallmentTransferCredit = 42,
    InternalTransferOut = 50,
    InternalTransferIn = 51,
    InternalTransferReversalIn = 52,
    InternalTransferReversalOut = 53
}
