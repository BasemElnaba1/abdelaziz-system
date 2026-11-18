using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Payment;

public sealed class BulkChequeReceiptViewModel
{
    [Required]
    [DataType(DataType.Date)]
    public DateTime? ReceivedDate { get; set; }

    public List<BulkChequeReceiptEntryViewModel> Cheques { get; set; } = [];
}

public sealed class BulkChequeReceiptEntryViewModel
{
    public bool Selected { get; set; }
    public int PaymentId { get; set; }
    public Guid PaymentVersion { get; set; }

    [StringLength(200)]
    public string BankName { get; set; } = string.Empty;

    [StringLength(100)]
    public string ChequeNo { get; set; } = string.Empty;
}
