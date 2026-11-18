using System.Net;
using System.Net.Mail;
using HossamFullAuth.Options;
using Microsoft.Extensions.Options;

namespace HossamFullAuth.Services.Email;

public sealed class SmtpEmailService(
    IOptionsSnapshot<EmailOptions> options,
    ILogger<SmtpEmailService> logger) : IEmailService
{
    public string ReadTemplate(string templatePath)
    {
        try
        {
            return File.ReadAllText(templatePath);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Email template could not be read from {TemplatePath}", templatePath);
            throw;
        }
    }

    public bool Send(string recipient, string subject, string htmlBody) =>
        SendCore(recipient, subject, htmlBody, []);

    public Task<bool> SendAsync(
        string recipient,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default) =>
        SendCoreAsync(recipient, subject, htmlBody, cancellationToken);

    public bool SendWithAttachments(
        string recipient,
        string subject,
        string attachmentsPath,
        string htmlBody) =>
        SendCore(recipient, subject, htmlBody,
        [
            Path.Combine(attachmentsPath, "unnamed.jpg"),
            Path.Combine(attachmentsPath, "unnamed2.jpg")
        ]);

    private bool SendCore(
        string recipient,
        string subject,
        string htmlBody,
        IReadOnlyCollection<string> attachmentPaths)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.Host)
            || string.IsNullOrWhiteSpace(settings.UserName)
            || string.IsNullOrWhiteSpace(recipient))
        {
            logger.LogWarning("Email delivery skipped because SMTP is not configured.");
            return false;
        }

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(settings.UserName, settings.FromName),
                Subject = subject,
                IsBodyHtml = true,
                Body = $"<!DOCTYPE html><html><head></head><body>{htmlBody}</body></html>"
            };
            message.To.Add(new MailAddress(recipient));
            var attachmentIndex = 0;
            foreach (var attachmentPath in attachmentPaths)
            {
                var attachment = new Attachment(attachmentPath);
                attachment.ContentId = Guid.NewGuid().ToString("N");
                if (attachment.ContentDisposition != null)
                    attachment.ContentDisposition.Inline = true;
                message.Attachments.Add(attachment);

                var placeholder = attachmentIndex == 0 ? "-img11-" : "-img22-";
                message.Body = message.Body.Replace(placeholder, $"cid:{attachment.ContentId}");
                attachmentIndex++;
            }

            using var client = new SmtpClient(settings.Host, settings.Port)
            {
                DeliveryMethod = SmtpDeliveryMethod.Network,
                EnableSsl = settings.EnableSsl,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(settings.UserName, settings.Password)
            };
            client.Send(message);
            return true;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Email delivery failed for recipient {Recipient}", recipient);
            return false;
        }
    }

    private async Task<bool> SendCoreAsync(
        string recipient,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.Host)
            || string.IsNullOrWhiteSpace(settings.UserName)
            || string.IsNullOrWhiteSpace(recipient))
        {
            logger.LogWarning("Email delivery skipped because SMTP is not configured.");
            return false;
        }

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(settings.UserName, settings.FromName),
                Subject = subject,
                IsBodyHtml = true,
                Body = $"<!DOCTYPE html><html><head></head><body>{htmlBody}</body></html>"
            };
            message.To.Add(new MailAddress(recipient));

            using var client = new SmtpClient(settings.Host, settings.Port)
            {
                DeliveryMethod = SmtpDeliveryMethod.Network,
                EnableSsl = settings.EnableSsl,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(settings.UserName, settings.Password)
            };
            await client.SendMailAsync(message, cancellationToken);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Email delivery failed for recipient {Recipient}", recipient);
            return false;
        }
    }
}
