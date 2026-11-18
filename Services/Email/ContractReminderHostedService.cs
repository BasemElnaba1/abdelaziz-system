namespace HossamFullAuth.Services.Email;

public sealed class ContractReminderHostedService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IHostEnvironment environment,
    IHostApplicationLifetime applicationLifetime,
    ILogger<ContractReminderHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (environment.IsEnvironment("Testing"))
            return;

        await WaitForApplicationStartedAsync(stoppingToken);

        if (environment.IsDevelopment())
            await RunCheckAsync("Development application startup", stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(GetDelayUntilNextRun(), timeProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            await RunCheckAsync("daily schedule", stoppingToken);
        }
    }

    private async Task WaitForApplicationStartedAsync(CancellationToken stoppingToken)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var startedRegistration = applicationLifetime.ApplicationStarted.Register(
            () => started.TrySetResult());
        using var stoppingRegistration = stoppingToken.Register(
            () => started.TrySetCanceled(stoppingToken));
        await started.Task;
    }

    private async Task RunCheckAsync(string trigger, CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<IContractReminderService>();
            var result = await service.RunAsync(stoppingToken);
            logger.LogInformation(
                "Contract reminder check completed from {Trigger}. Candidates: {Candidates}, sent: {Sent}, skipped: {Skipped}, failed: {Failed}",
                trigger,
                result.Candidates,
                result.Sent,
                result.Skipped,
                result.Failed);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The contract reminder check failed from {Trigger}.", trigger);
        }
    }

    private TimeSpan GetDelayUntilNextRun()
    {
        var now = timeProvider.GetLocalNow();
        var nextRun = now.Date.AddDays(1).AddHours(2);
        return nextRun - now;
    }
}
