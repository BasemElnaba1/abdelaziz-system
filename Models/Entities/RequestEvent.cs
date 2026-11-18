using HossamFullAuth.Models.Enums;
namespace HossamFullAuth.Models.Entities;
public sealed class RequestEvent
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public Request Request { get; set; } = null!;
    public string UserId { get; set; } = "";
    public DateTime OccurredAt { get; set; }
    public string Action { get; set; } = "";
    public StateOfRequest? PreviousStatus { get; set; }
    public StateOfRequest NewStatus { get; set; }
    public string? Text { get; set; }
    public bool Internal { get; set; }
    public string? AttachmentKey { get; set; }
    public int? SupplierId { get; set; }
}
