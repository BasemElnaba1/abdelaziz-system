using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Email;

public sealed class MaintenanceNotificationProcessor(AppDbContext db, IMaintenanceNotificationSender sender,
    TimeProvider clock, ILogger<MaintenanceNotificationProcessor> logger)
{
    public async Task ProcessAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var staleBefore = now.AddMinutes(-5);
        var stranded = await db.MaintenanceNotifications.Where(n => n.State == MaintenanceNotificationState.Sending && n.StartedAt < staleBefore)
            .ExecuteUpdateAsync(u => u.SetProperty(n => n.State, MaintenanceNotificationState.NeedsReview)
                .SetProperty(n => n.LastError, "Worker interrupted during delivery; check the mail server before retrying."), ct);
        if (stranded > 0) logger.LogWarning("{Count} interrupted maintenance notifications require delivery review", stranded);
        var jobs = await db.MaintenanceNotifications.AsNoTracking()
            .Where(n => n.State == MaintenanceNotificationState.Pending && n.NextAttemptAt <= now)
            .OrderBy(n => n.NextAttemptAt).ThenBy(n => n.CreatedAt).Take(20).ToListAsync(ct);
        foreach (var job in jobs)
        {
            ct.ThrowIfCancellationRequested();
            var started = clock.GetUtcNow().UtcDateTime;
            var claimed = await db.MaintenanceNotifications.Where(n => n.Id == job.Id && n.State == MaintenanceNotificationState.Pending && n.Attempts == job.Attempts)
                .ExecuteUpdateAsync(u => u.SetProperty(n => n.State, MaintenanceNotificationState.Sending)
                    .SetProperty(n => n.StartedAt, started).SetProperty(n => n.Attempts, n => n.Attempts + 1), ct);
            if (claimed == 0) continue; // Another worker already owns this delivery.
            NotificationDeliveryResult result;
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(60));
                result = await sender.SendAsync(job, timeout.Token);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Maintenance notification {NotificationId} delivery outcome is unknown", job.Id);
                result = new(NotificationDeliveryOutcome.UncertainFailure, "Delivery outcome is unknown; check the mail server before retrying.");
            }
            var attempts = job.Attempts + 1;
            var state = result.Outcome switch
            {
                NotificationDeliveryOutcome.Delivered => MaintenanceNotificationState.Sent,
                NotificationDeliveryOutcome.RetryableFailure when attempts < 5 => MaintenanceNotificationState.Pending,
                NotificationDeliveryOutcome.RetryableFailure => MaintenanceNotificationState.Failed,
                _ => MaintenanceNotificationState.NeedsReview
            };
            var finished = clock.GetUtcNow().UtcDateTime;
            var next = finished.AddMinutes(Math.Pow(2, attempts - 1));
            // Record outcomes even during graceful shutdown. Failed persistence leaves Sending, never a blind resend.
            using var persistTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await db.MaintenanceNotifications.Where(n => n.Id == job.Id && n.State == MaintenanceNotificationState.Sending && n.Attempts == attempts)
                .ExecuteUpdateAsync(u => u.SetProperty(n => n.State, state)
                    .SetProperty(n => n.SentAt, state == MaintenanceNotificationState.Sent ? finished : (DateTime?)null)
                    .SetProperty(n => n.NextAttemptAt, next).SetProperty(n => n.LastError, result.Error), persistTimeout.Token);
            if (state != MaintenanceNotificationState.Sent)
                logger.LogWarning("Maintenance notification {NotificationId} for request {RequestId} attempt {Attempt}: {State}. {Error}",
                    job.Id, job.RequestId, attempts, state, result.Error);
        }
    }
}
