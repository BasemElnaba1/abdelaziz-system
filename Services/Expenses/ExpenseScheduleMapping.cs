namespace HossamFullAuth.Services.Expenses;

public static class ExpenseScheduleMapping
{
    public static Models.Entities.Expenses CreatePendingForSupplierContract(int contractId) => new()
    {
        Amount = 0,
        Date = DateTime.Today,
        IsDone = false,
        SupplierContractId = contractId,
        ReceiptAtt = string.Empty,
        ApprovalAtt = string.Empty,
        Description = string.Empty
    };

    public static Models.Entities.Expenses CreatePendingForRequest(int requestId) => new()
    {
        Amount = 0,
        Date = DateTime.Today,
        IsDone = false,
        RequestId = requestId,
        ReceiptAtt = string.Empty,
        ApprovalAtt = string.Empty,
        Description = string.Empty
    };
}
