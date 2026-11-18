using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Contract;
using Type = HossamFullAuth.Models.Enums.Type;

namespace HossamFullAuth.Services.Contract;

public sealed class ContractScheduleService(IUnitOfWork unitOfWork) : IContractScheduleService
{
    public List<ContractOperationError> PopulateAndValidate(
        ViewContractViewModel contract,
        ContractPaymentScheduleSubmission schedule,
        string incompleteScheduleMessage,
        bool validateDates,
        bool roundSubmittedTax)
    {
        var errors = new List<ContractOperationError>();
        var complete = contract.NoOfPayments > 0
                       && schedule.Ids.Count >= contract.NoOfPayments
                       && schedule.Dates.Count >= contract.NoOfPayments
                       && schedule.Amounts.Count >= contract.NoOfPayments
                       && schedule.Types.Count >= contract.NoOfPayments
                       && schedule.States.Count >= contract.NoOfPayments;
        if (!complete)
        {
            errors.Add(new ContractOperationError(nameof(contract.NoOfPayments), incompleteScheduleMessage));
            return errors;
        }

        contract.Payments.Clear();
        for (var index = 0; index < contract.NoOfPayments; index++)
        {
            if (!int.TryParse(schedule.Ids[index], out var paymentId)
                || !DateTime.TryParse(schedule.Dates[index], out var paymentDate)
                || !decimal.TryParse(schedule.Amounts[index], out var paymentAmount)
                || !Enum.TryParse<State>(schedule.States[index], out var paymentState))
            {
                errors.Add(new ContractOperationError(nameof(contract.Payments),
                    $"Payment schedule row {index + 1} contains an invalid value."));
                continue;
            }
            contract.Payments.Add(ContractPaymentScheduleMapping.CreatePayment(
                contract, schedule, index, paymentId, paymentDate, paymentAmount, paymentState));
        }
        if (errors.Count > 0) return errors;

        var rentAmount = contract.Payments.Where(row => row.Type == PaymentType.RentPayment).Sum(row => row.Amount);
        var taxAmount = contract.Payments.Where(row => row.Type == PaymentType.VatPayment).Sum(row => row.Amount);
        var tenant = unitOfWork.TenantRepository.Get(contract.TenantId);
        if (tenant == null || tenant.IsDeleted)
            errors.Add(new ContractOperationError(nameof(contract.TenantId), "Select a valid tenant."));
        else if (tenant.Type == Type.HossamFullAuth)
        {
            var expectedTax = rentAmount
                              * (contract.HossamFullAuthTaxes == HossamFullAuthTaxes.WithTaxes ? 0.05m : 0m);
            var submittedTax = roundSubmittedTax ? Math.Round(taxAmount, 2) : taxAmount;
            if (expectedTax != submittedTax)
                errors.Add(new ContractOperationError(nameof(contract.HossamFullAuthTaxes),
                    "The VAT entry does not match the selected tax treatment."));
        }
        else
        {
            contract.HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes;
        }

        if (rentAmount != contract.ContractAmount)
            errors.Add(new ContractOperationError(nameof(contract.ContractAmount),
                "The installments must total the contract value."));
        if (validateDates && contract.StartDate >= contract.EndDate)
            errors.Add(new ContractOperationError(nameof(contract.EndDate), "End date must be after the start date."));
        return errors;
    }
}
