namespace HossamFullAuth.Services.Email;

public interface IContractReminderService
{
    Task<ContractReminderRunResult> RunAsync(CancellationToken cancellationToken = default);
}

public sealed record ContractReminderRunResult(int Candidates, int Sent, int Skipped, int Failed);
