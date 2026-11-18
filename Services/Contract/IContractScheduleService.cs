using HossamFullAuth.ViewModels.Contract;

namespace HossamFullAuth.Services.Contract;

public interface IContractScheduleService
{
    List<ContractOperationError> PopulateAndValidate(
        ViewContractViewModel contract,
        ContractPaymentScheduleSubmission schedule,
        string incompleteScheduleMessage,
        bool validateDates,
        bool roundSubmittedTax);
}
