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
        State paymentState)
    {
        var method = ResolvePaymentMethod(schedule.PaymentMethods?.ElementAtOrDefault(index), contract.TypeOfPayment);
        return new()
        {
            ScheduledChequeBankName = method == TypeOfPayment.Cheque ? schedule.BankNames.ElementAtOrDefault(index)?.Trim() ?? string.Empty : string.Empty,
            ScheduledChequeNumber = method == TypeOfPayment.Cheque ? schedule.ChequeNumbers.ElementAtOrDefault(index)?.Trim() ?? string.Empty : string.Empty,
            ScheduledTransferReference = method == TypeOfPayment.BankTransfer ? schedule.TransferReferences?.ElementAtOrDefault(index)?.Trim() ?? string.Empty : string.Empty,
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
            TypeOfPayment = method
        };
    }

    private static TypeOfPayment ResolvePaymentMethod(string? raw, TypeOfPayment fallback)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return fallback;
        if (int.TryParse(raw.Trim(), out var numeric) && Enum.IsDefined(typeof(TypeOfPayment), numeric))
            return (TypeOfPayment)numeric;
        if (Enum.TryParse<TypeOfPayment>(raw.Trim(), ignoreCase: true, out var parsed) && Enum.IsDefined(typeof(TypeOfPayment), parsed))
            return parsed;
        return fallback;
    }
}
