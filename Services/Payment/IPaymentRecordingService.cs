using HossamFullAuth.ViewModels.Payment;

namespace HossamFullAuth.Services.Payment;

public interface IPaymentRecordingService
{
    PaymentOperationResult Record(ViewPaymentViewModel payment);
    // Queues receipt using the caller's contract-creation transaction; caller commits or rolls back.
    PaymentOperationResult QueueContractChequeReceipt(Models.Entities.Payment payment, DateTime receivedDate);
    PaymentOperationResult RecordSelectedCheques(BulkChequeReceiptViewModel receipt);
    Task<CashTransferResult> TransferCashToBankAsync(IReadOnlyCollection<int> paymentIds, CancellationToken cancellationToken = default);
}
