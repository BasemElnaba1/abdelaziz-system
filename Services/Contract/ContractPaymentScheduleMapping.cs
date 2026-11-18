using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Payment;

namespace HossamFullAuth.Services.Contract;

public static class ContractPaymentScheduleMapping
{
    public static ViewPaymentViewModel CreatePayment(
        ViewContractViewModel contract,
        ContractPaymentScheduleSubmission schedule,
        int index,
        int paymentId,
        DateTime paymentDate,
        decimal paymentAmount,
        State paymentState) => new()
    {
        ScheduledChequeBankName = contract.TypeOfPayment == TypeOfPayment.Cheque ? schedule.BankNames.ElementAtOrDefault(index)?.Trim() ?? string.Empty : string.Empty,
        ScheduledChequeNumber = contract.TypeOfPayment == TypeOfPayment.Cheque ? schedule.ChequeNumbers.ElementAtOrDefault(index)?.Trim() ?? string.Empty : string.Empty,
        Id = paymentId,
        Amount = paymentAmount,
        ContractId = contract.Id,
        Date = paymentDate,
        ObligationPeriodStart = paymentDate.Date,
        ObligationPeriodEnd = paymentDate.Date,
        State = paymentState,
        Type = schedule.Types[index] == "0"
            ? PaymentType.VatPayment
            : PaymentType.RentPayment,
        TypeOfPayment = contract.TypeOfPayment
    };
}
