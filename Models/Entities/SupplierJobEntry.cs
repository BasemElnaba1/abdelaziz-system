using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.Models.Entities;

// Append-only work history, separate from the accounting ledger and payment state.
public sealed class SupplierJobEntry
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public Request Request { get; set; } = null!;
    public int SupplierId { get; set; }
    public DateTime RecordedAt { get; set; }
    [MaxLength(2000)] public string ActionsTaken { get; set; } = string.Empty;
    [MaxLength(2000)] public string SpareParts { get; set; } = string.Empty;
    public decimal Cost { get; set; }
    public string? InvoiceKey { get; set; }
    public string? PhotoKey { get; set; }
    public bool IsVerificationSubmission { get; set; }
    public bool Completed { get; set; }
}
