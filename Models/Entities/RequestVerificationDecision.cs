using System.ComponentModel.DataAnnotations;
namespace HossamFullAuth.Models.Entities;
public enum RequestVerificationDecisionKind { Confirmed, Returned }
public sealed class RequestVerificationDecision
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public Request Request { get; set; } = null!;
    public int SubmissionId { get; set; }
    public SupplierJobEntry Submission { get; set; } = null!;
    public string EmployeeId { get; set; } = "";
    public Users Employee { get; set; } = null!;
    public DateTime DecidedAt { get; set; }
    public RequestVerificationDecisionKind Decision { get; set; }
    [MaxLength(1000)] public string? ReturnReason { get; set; }
}
