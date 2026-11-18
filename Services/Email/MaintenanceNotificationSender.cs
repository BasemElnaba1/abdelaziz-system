using System.Net;
using System.Net.Mail;
using HossamFullAuth.Options;
using HossamFullAuth.Models.Entities;
using Microsoft.Extensions.Options;

namespace HossamFullAuth.Services.Email;

public enum NotificationDeliveryOutcome { Delivered, RetryableFailure, UncertainFailure }
public sealed record NotificationDeliveryResult(NotificationDeliveryOutcome Outcome, string? Error = null);
public interface IMaintenanceNotificationSender
{
    Task<NotificationDeliveryResult> SendAsync(MaintenanceNotification notification, CancellationToken ct);
}

// Reuses the application's SMTP configuration; other email flows remain unchanged.
public sealed class MaintenanceNotificationSender(IOptions<EmailOptions> options, ILogger<MaintenanceNotificationSender> logger) : IMaintenanceNotificationSender
{
    public async Task<NotificationDeliveryResult> SendAsync(MaintenanceNotification notification, CancellationToken ct)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.Host) || string.IsNullOrWhiteSpace(settings.UserName))
            return new(NotificationDeliveryOutcome.RetryableFailure, "SMTP is not configured.");
        var deliveryStarted = false;
        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(settings.UserName, settings.FromName), Subject = notification.Subject,
                IsBodyHtml = true, Body = $"<!DOCTYPE html><html><body>{notification.HtmlBody}</body></html>"
            };
            message.To.Add(new MailAddress(notification.Recipient));
            // Stable tracing identifier; SMTP itself does not guarantee idempotency.
            message.Headers.Add("Message-ID", $"<maintenance-{notification.Id:N}@{message.From.Host}>");
            using var client = new SmtpClient(settings.Host, settings.Port)
            {
                DeliveryMethod = SmtpDeliveryMethod.Network, EnableSsl = settings.EnableSsl,
                UseDefaultCredentials = false, Credentials = new NetworkCredential(settings.UserName, settings.Password)
            };
            ct.ThrowIfCancellationRequested();
            deliveryStarted = true;
            await client.SendMailAsync(message, ct);
            return new(NotificationDeliveryOutcome.Delivered);
        }
        catch (SmtpException ex) when ((int)ex.StatusCode >= 400 && (int)ex.StatusCode < 600)
        {
            logger.LogWarning(ex, "SMTP rejected maintenance notification {NotificationId}", notification.Id);
            // An explicit negative server reply means this single-recipient message was not accepted.
            return new(NotificationDeliveryOutcome.RetryableFailure, $"SMTP rejected delivery ({(int)ex.StatusCode}).");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Maintenance notification {NotificationId} could not be confirmed", notification.Id);
            return new(deliveryStarted ? NotificationDeliveryOutcome.UncertainFailure : NotificationDeliveryOutcome.RetryableFailure,
                $"{ex.GetType().Name}: {(deliveryStarted ? "Delivery acceptance is unknown; check the mail server before retrying." : "Delivery could not start.")}");
        }
    }
}
