namespace HossamFullAuth.Services.Unit;

public sealed class UnitOccupancySyncHostedService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IHostEnvironment environment,
    IHostApplicationLifetime applicationLifetime,
    ILogger<UnitOccupancySyncHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (environment.IsEnvironment("Testing"))
            return;

        await WaitForApplicationStartedAsync(stoppingToken);
        await RunSyncAsync("application startup", stoppingToken);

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

            await RunSyncAsync("daily schedule", stoppingToken);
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

    private async Task RunSyncAsync(string trigger, CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var syncService = scope.ServiceProvider.GetRequiredService<IUnitOccupancySyncService>();
            var released = await syncService.ReleaseExpiredUnitsAsync(stoppingToken);
            if (released > 0)
            {
                logger.LogInformation(
                    "Released {ReleasedCount} occupied unit(s) with ended contracts from {Trigger}.",
                    released,
                    trigger);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unit occupancy sync failed from {Trigger}.", trigger);
        }
    }

    private TimeSpan GetDelayUntilNextRun()
    {
        var now = timeProvider.GetLocalNow();
        var nextRun = now.Date.AddDays(1).AddMinutes(5);
        return nextRun - now;
    }
}
