using System;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.ViewModels.Payment;

public sealed record PaymentStatusBadgeModel(string Label, string Classes)
{
    public static PaymentStatusBadgeModel Create(State state, DateTime dueDate, DateTime asOf)
    {
        var overdue = state == State.PendingPayment && dueDate.Date < asOf.Date;
        return state switch
        {
            State.ClearPayment => new("Paid", "bg-emerald-100 text-emerald-700"),
            State.BouncePayment => new("Bounced", "bg-red-100 text-red-700"),
            State.CasePayment => new("Case", "bg-red-100 text-red-700"),
            _ when overdue => new("Overdue", "bg-red-100 text-red-700"),
            _ => new("Pending", "bg-amber-100 text-amber-700")
        };
    }
}
