namespace HossamFullAuth.Services.Email;

public interface ITenantEmailService
{
    Task<TenantEmailResult> SendChequeReturnedAsync(int chequeId, CancellationToken cancellationToken = default);

    Task<TenantEmailResult> SendAsync(
        int tenantId,
        int? contractId,
        string subject,
        string message,
        CancellationToken cancellationToken = default);

    Task<TenantEmailResult> SendContractExpiryReminderAsync(
        int contractId,
        DateTime applicationDate,
        CancellationToken cancellationToken = default);

    Task<PropertyBroadcastPreview?> GetPropertyBroadcastPreviewAsync(
        int propertyId,
        CancellationToken cancellationToken = default);

    Task<PropertyBroadcastResult> SendPropertyBroadcastAsync(
        int propertyId,
        string subject,
        string message,
        CancellationToken cancellationToken = default);
}

public sealed record TenantEmailResult(bool Succeeded, bool Skipped, string Message)
{
    public static TenantEmailResult Success() => new(true, false, "Email sent successfully.");
    public static TenantEmailResult Failure(string message) => new(false, false, message);
    public static TenantEmailResult Skip(string message) => new(false, true, message);
}

public sealed record PropertyBroadcastRecipient(
    int TenantId,
    int ContractId,
    string TenantName,
    string Email,
    string UnitNumber);

public sealed record PropertyBroadcastPreview(
    int PropertyId,
    string PropertyName,
    IReadOnlyList<PropertyBroadcastRecipient> Recipients,
    int Skipped);

public sealed record PropertyBroadcastResult(int Sent, int Failed, int Skipped);
