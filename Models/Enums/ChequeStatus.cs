namespace HossamFullAuth.Models.Enums;

public enum ChequeStatus
{
    Received = 0,
    SentToBank = 1,
    Withdrawn = 2,
    Returned = 3,
    Settled = 4,
    Cancelled = 5,
    HeldForLegal = 6
}
