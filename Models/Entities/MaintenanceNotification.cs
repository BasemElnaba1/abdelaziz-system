namespace HossamFullAuth.Models.Entities;

public enum MaintenanceNotificationState { Pending, Sending, Sent, NeedsReview, Failed }

// Transactional outbox: one independently retryable delivery per request/recipient.
public sealed class MaintenanceNotification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int RequestId { get; set; }
    public Request Request { get; set; } = null!;
    public string Recipient { get; set; } = "";
    public string Subject { get; set; } = "";
    public string HtmlBody { get; set; } = "";
    public MaintenanceNotificationState State { get; set; }
    public int Attempts { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;
    public DateTime? StartedAt { get; set; }
    public DateTime? SentAt { get; set; }
    public string? LastError { get; set; }
}
