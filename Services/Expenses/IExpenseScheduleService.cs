using HossamFullAuth.ViewModels.SupplierContractViewModel;
using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.Expenses;

namespace HossamFullAuth.Services.Expenses;

public interface IExpenseScheduleService
{
    bool CreateForSupplierContract(int? supplierContractId);
    bool QueueForSupplierContract(int supplierContractId, IReadOnlyList<SupplierContractPaymentInput>? payments = null);
    ExpenseScheduleOperationResult SynchronizeSupplierContractSchedule(
        int supplierContractId,
        int numberOfPayments);
    bool CreateForRequest(int? requestId);
    bool QueueForRequest(int requestId);
    void CreateSubmittedRequestSchedule(CreateRequestViewModel request);
    ExpenseScheduleOperationResult ChangePaymentCount(
        int? id,
        ExpenseSourceType sourceType,
        int numberOfPayments);
}
