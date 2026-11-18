using HossamFullAuth.Services.Email;

namespace HossamFullAuth.Tests.Infrastructure;

public sealed class FakeEmailService : IEmailService, IMaintenanceNotificationSender
{
    public bool Succeeds { get; set; } = true;

    public List<(string Recipient, string Subject)> Sent { get; } = [];

    public string ReadTemplate(string templatePath) => "test template";

    public bool Send(string recipient, string subject, string htmlBody)
    {
        Sent.Add((recipient, subject));
        return Succeeds;
    }

    public Task<bool> SendAsync(
        string recipient,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Send(recipient, subject, htmlBody));

    public Task<NotificationDeliveryResult> SendAsync(HossamFullAuth.Models.Entities.MaintenanceNotification notification, CancellationToken ct) =>
        Task.FromResult(new NotificationDeliveryResult(Send(notification.Recipient, notification.Subject, notification.HtmlBody)
            ? NotificationDeliveryOutcome.Delivered : NotificationDeliveryOutcome.RetryableFailure, Succeeds ? null : "Test failure"));

    public bool SendWithAttachments(string recipient, string subject, string attachmentsPath, string htmlBody) =>
        Send(recipient, subject, htmlBody);
}
