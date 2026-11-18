using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Request;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Email;

public sealed class MaintenanceNotificationQueue(AppDbContext db)
{
    // Only definitively failed deliveries may be retried without a delivery investigation.
    public async Task<bool> RetryFailedAsync(Guid id, CancellationToken ct = default) =>
        await db.MaintenanceNotifications.Where(n => n.Id == id && n.State == MaintenanceNotificationState.Failed)
            .ExecuteUpdateAsync(u => u.SetProperty(n => n.State, MaintenanceNotificationState.Pending)
                .SetProperty(n => n.Attempts, 0).SetProperty(n => n.NextAttemptAt, DateTime.UtcNow), ct) == 1;

    // Jobs become visible to the worker only when the caller commits the request.
    public async Task StageAsync(Models.Entities.Request request, CancellationToken ct)
    {
        var recipients = new List<string>();
        if (request.SupplierId != null)
        {
            var address = await SupplierRequestEligibility.Approved(db).Where(s => s.Id == request.SupplierId)
                .Select(s => s.Email).SingleOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(address)) recipients.Add(address);
        }
        if (request.SupplierId == null || request.Priority == RequestPriority.Urgent)
            recipients.AddRange(await db.Users.Where(u => u.Email != null && db.UserRoles.Any(ur => ur.UserId == u.Id
                && db.Roles.Any(r => r.Id == ur.RoleId && (r.Name == ApplicationRoles.Employee || r.Name == ApplicationRoles.Admin))))
                .Select(u => u.Email!).ToListAsync(ct));
        var existing = request.Id == 0 ? new List<string>() : await db.MaintenanceNotifications
            .Where(n => n.RequestId == request.Id).Select(n => n.Recipient).ToListAsync(ct);
        existing.AddRange(db.MaintenanceNotifications.Local.Where(n => ReferenceEquals(n.Request, request)).Select(n => n.Recipient));
        foreach (var address in recipients.Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim().ToLowerInvariant()).Distinct().Except(existing, StringComparer.OrdinalIgnoreCase))
            db.MaintenanceNotifications.Add(new MaintenanceNotification
            {
                Request = request, Recipient = address,
                Subject = $"{request.Priority} maintenance request #{request.Id}",
                HtmlBody = $"<p>Maintenance request #{request.Id}: {(request.SupplierId == null ? "No matching supplier; supervisor intervention required." : "Assigned supplier action required.")}</p>"
            });
    }
}

public sealed class MaintenanceNotificationSignal : IDisposable
{
    private readonly SemaphoreSlim available = new(0, 1);
    public void Wake() { try { available.Release(); } catch (SemaphoreFullException) { } }
    public Task<bool> WaitAsync(CancellationToken ct) => available.WaitAsync(TimeSpan.FromSeconds(5), ct);
    public void Dispose() => available.Dispose();
}
