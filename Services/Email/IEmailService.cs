namespace HossamFullAuth.Services.Email;

public interface IEmailService
{
    string ReadTemplate(string templatePath);
    bool Send(string recipient, string subject, string htmlBody);
    Task<bool> SendAsync(
        string recipient,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default);
    bool SendWithAttachments(string recipient, string subject, string attachmentsPath, string htmlBody);
}
