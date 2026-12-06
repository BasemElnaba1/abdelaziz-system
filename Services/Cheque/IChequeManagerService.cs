using HossamFullAuth.ViewModels.Cheque;

namespace HossamFullAuth.Services.Cheques;

public interface IChequeManagerService
{
    IReadOnlyList<ViewChequeViewModel> GetAll();
    ChequeIndexViewModel GetIndexPage(DateTime asOf);
    ViewChequeViewModel? Get(int id);
    ChequeSettlementJournalViewModel? GetSettlement(int chequeId);
    int? Create(CreateChequeViewModel viewModel);
    bool Edit(ViewChequeViewModel viewModel);
    ChequeWorkflowViewModel? GetWorkflow(int id, ChequeWorkflowOperation operation, DateTime asOfDate);
    ChequeOperationResult SendToBank(ChequeWorkflowViewModel viewModel);
    BatchClearanceViewModel? GetBatchClearance(int batchId, IReadOnlyCollection<int> chequeIds);
    ChequeOperationResult ClearBatch(BatchClearanceViewModel model);
    ChequeOperationResult MarkWithdrawn(ChequeWorkflowViewModel viewModel);
    ChequeOperationResult MarkReturned(ChequeWorkflowViewModel viewModel);
    SettleReturnedChequeViewModel? GetSettleReturned(int chequeId, DateTime asOfDate);
    ChequeOperationResult SettleReturned(SettleReturnedChequeViewModel viewModel);
    CreateChequeBankBatchViewModel? GetCreateBankBatch(IReadOnlyCollection<int> chequeIds, DateTime asOfDate);
    ChequeBankBatchOperationResult CreateBankBatch(CreateChequeBankBatchViewModel viewModel);
    IReadOnlyList<ChequeBankBatchListItemViewModel> GetBankBatches();
    ChequeBankBatchDetailsViewModel? GetBankBatch(int id);
    ChequeBankBatchReceiptUpdateViewModel? GetBankReceipt(int id);
    ChequeOperationResult UpdateBankReceipt(ChequeBankBatchReceiptUpdateViewModel viewModel);
    string? GetBankReceiptAttachmentStorageKey(int id);
    string? GetProofAttachmentStorageKey(int id, ChequeWorkflowOperation operation);
    string? GetSettlementProofAttachmentStorageKey(int settlementId);
    byte[]? ExportBankBatchReceiptPdf(int id);
}
