namespace HossamFullAuth.ViewModels.Investment;

public sealed record InvestmentInstallmentSubmission(
    IReadOnlyList<string> Dates,
    IReadOnlyList<string> Amounts);

public sealed class InvestmentOperationResult
{
    public bool Succeeded => Errors.Count == 0;
    public List<KeyValuePair<string, string>> Errors { get; } = [];

    public void AddError(string key, string message) => Errors.Add(new(key, message));
}
