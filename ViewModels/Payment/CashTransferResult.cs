namespace HossamFullAuth.ViewModels.Payment;

public sealed record CashTransferResult(
    bool Succeeded,
    string Message,
    int TransferredCount = 0,
    decimal TransferredAmount = 0m,
    DateTime? TransferredAt = null)
{
    public static CashTransferResult Success(int count, decimal amount, DateTime transferredAt) =>
        new(true, $"Transferred {count} cash payment(s) totaling AED {amount:N2} to the bank account.", count, amount, transferredAt);

    public static CashTransferResult Failure(string message) =>
        new(false, message);
}
