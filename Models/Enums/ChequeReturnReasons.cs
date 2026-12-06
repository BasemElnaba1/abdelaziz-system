namespace HossamFullAuth.Models.Enums;

public static class ChequeReturnReasons
{
    public const string InsufficientFunds = "Insufficient Funds";
    public const string SignatureMismatch = "Signature Mismatch";
    public const string AccountClosed = "Account Closed";
    public const string PostDatedIssue = "Post-Dated Issue";
    public const string Other = "Other";

    public static readonly IReadOnlyList<string> Standard =
    [
        InsufficientFunds,
        SignatureMismatch,
        AccountClosed,
        PostDatedIssue,
        Other
    ];
}

