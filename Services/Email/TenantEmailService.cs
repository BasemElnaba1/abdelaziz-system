using System.Net;
using System.Net.Mail;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Email;

public sealed class TenantEmailService(
    AppDbContext context,
    IEmailService emailService,
    TimeProvider timeProvider,
    ILogger<TenantEmailService> logger) : ITenantEmailService
{
    public const string ManualEmailType = "Manual";
    public const string ContractExpiry15DayType = "ContractExpiry15Day";
    public const string ContractExpiry30DayType = "ContractExpiry30Day";
    public const string PropertyBroadcastType = "PropertyBroadcast";

    public async Task<TenantEmailResult> SendChequeReturnedAsync(int chequeId, CancellationToken cancellationToken = default)
    {
        var payment = await context.Payments.AsNoTracking()
            .Include(item => item.Contract).ThenInclude(contract => contract.Tenant)
            .Include(item => item.Chqeue)
            .SingleOrDefaultAsync(item => !item.IsDeleted && item.ChqeueId == chequeId, cancellationToken);
        if (payment == null) return TenantEmailResult.Skip("No tenant payment is linked to this cheque.");
        var cheque = payment.Chqeue;
        if (cheque == null || cheque.IsDeleted || cheque.Status != ChequeStatus.Returned)
            return TenantEmailResult.Skip("The cheque is not returned.");
        var tenant = payment.Contract.Tenant;
        if (tenant.IsDeleted || !MailAddress.TryCreate(tenant.Email?.Trim(), out var address))
            return TenantEmailResult.Failure("The cheque was returned, but the tenant has no valid email address.");
        var message = $"Dear {tenant.FirstName} {tenant.LastName},\n\n" +
            $"Your cheque has been returned by the bank.\n" +
            $"Cheque number: {cheque.ChequeNo}\nIssuing bank: {cheque.BankName}\n" +
            $"Amount: AED {cheque.Amount:N2}\nDue date: {payment.Date:dd MMM yyyy}\n" +
            $"Contract: {payment.Contract.InvoiceNo}\nReturn date: {cheque.ReturnedDate:dd MMM yyyy}\n" +
            $"Return reason: {cheque.ReturnReason}\n\n" +
            "The payment remains unpaid. Please contact property management to arrange payment.";
        return await DeliverAndLogAsync(tenant.Id, payment.ContractId, address.Address,
            "ChequeReturned", "Cheque Returned – Payment Outstanding", EncodeMessage(message), null, cancellationToken);
    }

    public async Task<TenantEmailResult> SendAsync(
        int tenantId,
        int? contractId,
        string subject,
        string message,
        CancellationToken cancellationToken = default)
    {
        var tenant = await context.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == tenantId && !item.IsDeleted, cancellationToken);
        if (tenant == null)
            return TenantEmailResult.Failure("Tenant was not found.");
        if (string.IsNullOrWhiteSpace(tenant.Email))
            return TenantEmailResult.Failure("The tenant does not have an email address.");

        if (contractId.HasValue && !await context.Contracts.AsNoTracking().AnyAsync(
                contract => contract.Id == contractId.Value
                            && contract.TenantId == tenantId
                            && !contract.IsDeleted,
                cancellationToken))
        {
            return TenantEmailResult.Failure("The contract does not belong to this tenant.");
        }

        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(message))
            return TenantEmailResult.Failure("Subject and message are required.");

        var cleanSubject = subject.Trim();
        var cleanMessage = message.Trim();

        var htmlBody = EncodeMessage(cleanMessage);
        return await DeliverAndLogAsync(
            tenant.Id,
            contractId,
            tenant.Email,
            ManualEmailType,
            cleanSubject,
            htmlBody,
            null,
            cancellationToken);
    }

    public async Task<TenantEmailResult> SendContractExpiryReminderAsync(
        int contractId,
        DateTime applicationDate,
        CancellationToken cancellationToken = default)
    {
        applicationDate = applicationDate.Date;
        var contract = await context.Contracts.AsNoTracking()
            .Include(item => item.Tenant)
            .Include(item => item.Unit)
            .ThenInclude(unit => unit.Project)
            .FirstOrDefaultAsync(item => item.Id == contractId, cancellationToken);

        if (contract == null || contract.IsDeleted)
            return TenantEmailResult.Skip("Contract was not found.");
        if (contract.ContractState != ContractState.New)
            return TenantEmailResult.Skip("Contract is not active.");
        var remainingDays = (contract.EndDate.Date - applicationDate).Days;
        if (remainingDays is not (30 or 15))
            return TenantEmailResult.Skip("Contract is not due for a 30-day or 15-day reminder.");
        var reminderType = remainingDays == 30 ? ContractExpiry30DayType : ContractExpiry15DayType;
        if (contract.Tenant.IsDeleted || string.IsNullOrWhiteSpace(contract.Tenant.Email))
            return TenantEmailResult.Skip("Tenant email is missing.");

        var existing = await context.TenantEmailLogs.AsNoTracking().AnyAsync(
            log => log.ContractId == contract.Id && log.Type == reminderType,
            cancellationToken);
        if (existing)
            return TenantEmailResult.Skip($"The {remainingDays}-day reminder has already been processed.");

        var tenantName = $"{contract.Tenant.FirstName} {contract.Tenant.LastName}".Trim();
        var propertyName = WebUtility.HtmlEncode(contract.Unit.Project.Name);
        var unitNumber = WebUtility.HtmlEncode(contract.Unit.Name);
        var subject = $"Contract Expiry Reminder – {remainingDays} Days Remaining";
        var body = $"<p>Dear {WebUtility.HtmlEncode(tenantName)},</p>" +
                   $"<p>This is a reminder that your tenancy contract for {propertyName} / Unit {unitNumber} " +
                   $"will expire on {contract.EndDate:dd MMMM yyyy}.</p>" +
                   $"<p>There are {remainingDays} days remaining until the end of your contract.</p>" +
                   "<p>Please contact our management team if you would like to renew the contract or need any assistance.</p>" +
                   "<p>Best regards,<br />Real Estate Management</p>";

        var reservation = new TenantEmailLog
        {
            ContractId = contract.Id,
            TenantId = contract.TenantId,
            Email = contract.Tenant.Email,
            Type = reminderType,
            Subject = subject,
            Message = body,
            SentAt = timeProvider.GetUtcNow().UtcDateTime,
            Success = false,
            Error = "Delivery pending."
        };
        context.TenantEmailLogs.Add(reservation);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            context.Entry(reservation).State = EntityState.Detached;
            if (await context.TenantEmailLogs.AsNoTracking().AnyAsync(
                    log => log.ContractId == contract.Id && log.Type == reminderType,
                    cancellationToken))
            {
                return TenantEmailResult.Skip($"The {remainingDays}-day reminder has already been processed.");
            }

            logger.LogError(exception, "Contract reminder reservation failed for contract {ContractId}", contract.Id);
            return TenantEmailResult.Failure("The reminder could not be safely reserved for delivery.");
        }

        return await DeliverAndLogAsync(
            contract.TenantId,
            contract.Id,
            contract.Tenant.Email,
            reminderType,
            subject,
            body,
            reservation,
            cancellationToken);
    }

    public async Task<PropertyBroadcastPreview?> GetPropertyBroadcastPreviewAsync(
        int propertyId,
        CancellationToken cancellationToken = default)
    {
        var applicationDate = timeProvider.GetLocalNow().Date;
        var nextApplicationDate = applicationDate.AddDays(1);
        var property = await context.Projects.AsNoTracking()
            .Where(project => project.Id == propertyId && !project.IsDeleted)
            .Select(project => new { project.Id, project.Name })
            .FirstOrDefaultAsync(cancellationToken);
        if (property == null)
            return null;

        var activeResidents = await context.Contracts.AsNoTracking()
            .Where(contract => !contract.IsDeleted
                               && contract.ContractState == ContractState.New
                               && contract.StartDate < nextApplicationDate
                               && contract.EndDate >= applicationDate
                               && !contract.Tenant.IsDeleted
                               && !contract.Unit.IsDeleted
                               && contract.Unit.ProjectId == propertyId)
            .OrderBy(contract => contract.Id)
            .Select(contract => new
            {
                contract.Id,
                contract.TenantId,
                TenantName = contract.Tenant.FirstName + " " + contract.Tenant.LastName,
                contract.Tenant.Email,
                UnitNumber = contract.Unit.Name
            })
            .ToListAsync(cancellationToken);

        var recipients = new List<PropertyBroadcastRecipient>();
        var recipientByEmail = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var skipped = 0;
        foreach (var resident in activeResidents)
        {
            if (!MailAddress.TryCreate(resident.Email?.Trim(), out var parsedEmail))
            {
                skipped++;
                continue;
            }

            var normalizedEmail = parsedEmail.Address;
            if (recipientByEmail.TryGetValue(normalizedEmail, out var existingIndex))
            {
                var existing = recipients[existingIndex];
                if (!existing.UnitNumber.Split(", ", StringSplitOptions.RemoveEmptyEntries)
                        .Contains(resident.UnitNumber, StringComparer.OrdinalIgnoreCase))
                {
                    recipients[existingIndex] = existing with
                    {
                        UnitNumber = $"{existing.UnitNumber}, {resident.UnitNumber}"
                    };
                }
                skipped++;
                continue;
            }

            recipientByEmail.Add(normalizedEmail, recipients.Count);
            recipients.Add(new PropertyBroadcastRecipient(
                resident.TenantId,
                resident.Id,
                resident.TenantName.Trim(),
                normalizedEmail,
                resident.UnitNumber));
        }

        return new PropertyBroadcastPreview(property.Id, property.Name, recipients, skipped);
    }

    public async Task<PropertyBroadcastResult> SendPropertyBroadcastAsync(
        int propertyId,
        string subject,
        string message,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(message))
            return new PropertyBroadcastResult(0, 0, 0);

        var preview = await GetPropertyBroadcastPreviewAsync(propertyId, cancellationToken);
        if (preview == null)
            return new PropertyBroadcastResult(0, 0, 0);

        var sent = 0;
        var failed = 0;
        foreach (var recipient in preview.Recipients)
        {
            var personalizedSubject = ReplaceBroadcastVariables(
                subject.Trim(),
                recipient,
                preview.PropertyName);
            var personalizedMessage = ReplaceBroadcastVariables(
                message.Trim(),
                recipient,
                preview.PropertyName);
            var result = await DeliverAndLogAsync(
                recipient.TenantId,
                recipient.ContractId,
                recipient.Email,
                PropertyBroadcastType,
                personalizedSubject,
                EncodeMessage(personalizedMessage),
                null,
                cancellationToken);
            if (result.Succeeded)
            {
                sent++;
                logger.LogInformation(
                    "Property broadcast sent to tenant {TenantId} for property {PropertyId}.",
                    recipient.TenantId,
                    propertyId);
            }
            else
            {
                failed++;
                logger.LogWarning(
                    "Property broadcast failed for tenant {TenantId} and property {PropertyId}: {Reason}",
                    recipient.TenantId,
                    propertyId,
                    result.Message);
            }
        }

        return new PropertyBroadcastResult(sent, failed, preview.Skipped);
    }

    private async Task<TenantEmailResult> DeliverAndLogAsync(
        int tenantId,
        int? contractId,
        string recipient,
        string type,
        string subject,
        string htmlBody,
        TenantEmailLog? log,
        CancellationToken cancellationToken)
    {
        var sent = false;
        string? error = null;
        try
        {
            sent = await emailService.SendAsync(recipient, subject, htmlBody, cancellationToken);
            if (!sent)
                error = "The configured email provider did not accept the message.";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            error = "Email delivery failed unexpectedly.";
            logger.LogError(exception, "Tenant email delivery failed for tenant {TenantId}", tenantId);
        }

        log ??= new TenantEmailLog
        {
            ContractId = contractId,
            TenantId = tenantId,
            Email = recipient,
            Type = type,
            Subject = subject,
            Message = htmlBody
        };
        if (log.Id == 0)
            context.TenantEmailLogs.Add(log);
        log.SentAt = timeProvider.GetUtcNow().UtcDateTime;
        log.Success = sent;
        log.Error = error;

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Tenant email result could not be logged for tenant {TenantId}", tenantId);
            return TenantEmailResult.Failure(sent
                ? "Email was sent, but its delivery log could not be saved."
                : "Email delivery failed and its log could not be saved.");
        }

        return sent
            ? TenantEmailResult.Success()
            : TenantEmailResult.Failure("Email could not be sent. Please check the email configuration and try again.");
    }

    private static string EncodeMessage(string message) =>
        WebUtility.HtmlEncode(message)
            .Replace("\r\n", "<br />", StringComparison.Ordinal)
            .Replace("\n", "<br />", StringComparison.Ordinal);

    private static string ReplaceBroadcastVariables(
        string template,
        PropertyBroadcastRecipient recipient,
        string propertyName) => template
        .Replace("{TenantName}", recipient.TenantName, StringComparison.Ordinal)
        .Replace("{PropertyName}", propertyName, StringComparison.Ordinal)
        .Replace("{UnitNumber}", recipient.UnitNumber, StringComparison.Ordinal);
}
