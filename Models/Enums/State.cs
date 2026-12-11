namespace HossamFullAuth.Models.Enums
{
    public enum State
    {
        ClearPayment,
        PendingPayment,
        BouncePayment,
        CasePayment,
        FrozenLegal = 4,
        BadDebt = 5,
        Voided = 6
    }
}