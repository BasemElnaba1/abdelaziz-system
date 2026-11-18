using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.ViewModels.Cheque;

public sealed class BatchClearanceViewModel
{
    public int BatchId { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    [Required, DataType(DataType.Date)]
    public DateTime? ClearanceDate { get; set; } = DateTime.Today;
    public IFormFile? ProofAttachment { get; set; }
    public List<BatchClearanceItem> Cheques { get; set; } = [];
    public decimal TotalAmount => Cheques.Sum(cheque => cheque.Amount);
}

public sealed class BatchClearanceItem
{
    public int Id { get; set; }
    public Guid Version { get; set; }
    public Guid? LinkedPaymentVersion { get; set; }
    public Guid? BankAccountVersion { get; set; }
    public string ChequeNo { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}
