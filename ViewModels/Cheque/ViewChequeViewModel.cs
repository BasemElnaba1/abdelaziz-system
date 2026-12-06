using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.ViewModels.Cheque
{
    public class ViewChequeViewModel
    {
        public string ReturnProofAtt { get; set; } = string.Empty;
        public int Id { get; set; }
        public Guid Version { get; set; }

        //
        [Display(Name = "Bank Name")]
        public string? BankName { get; set; }

        //
        [Display(Name = "Cheque No")]
        public string? ChequeNo { get; set; }

        //
        [DataType(DataType.Date)]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Received Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime ReceivedDate { get; set; }

        //
        [Display(Name = "Date Cash Inside Account")]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime? DateInsideAccount { get; set; }

        //
        [Display(Name = "Date of Collect")]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime? DateOfCollect { get; set; }

        public ChequeStatus Status { get; set; }
        public DateTime? ReturnedDate { get; set; }
        public string ReturnReason { get; set; } = string.Empty;
        public decimal BounceFee { get; set; }
        public string ReturnNotes { get; set; } = string.Empty;
        public int DepositAttemptCount { get; set; }
        public int? OriginalChequeId { get; set; }
        public string OriginalChequeNo { get; set; } = string.Empty;
        public decimal TotalDue => Amount + BounceFee;
        public decimal TotalSettled { get; set; }
        public decimal PendingReplacementTotal { get; set; }
        public decimal RemainingBalance { get; set; }
        public decimal AvailableToAllocate { get; set; }
        public IReadOnlyList<ChequeSettlementItemViewModel> Settlements { get; set; } = [];
        public IReadOnlyList<ChequeReplacementLinkViewModel> ReplacementCheques { get; set; } = [];
        public bool CanSettleReturned => Status == ChequeStatus.Returned && RemainingBalance > 0;
        public int? BankAccountsId { get; set; }
        public string BankAccountName { get; set; } = string.Empty;
        public int? ChequeBankBatchId { get; set; }
        public string BatchNumber { get; set; } = string.Empty;
        public DateTime? DueDate { get; set; }
        public string PayerName { get; set; } = string.Empty;
        public bool IsReadyForBank { get; set; }
        public bool CanEditOriginalDetails => Status == ChequeStatus.Received;
        public bool CanSubmitToBank => Status == ChequeStatus.Received && IsReadyForBank;
        public bool CanRecordBankResult => Status == ChequeStatus.SentToBank;
        public IReadOnlyList<ChequeRelatedRecordViewModel> RelatedRecords { get; set; } = [];

        //
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation",
            ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Amount")]
        public decimal Amount { get; set; }

        //
        [Display(Name = "Cheque State")]
        public bool ChequeStateValid => ReceivedDate.AddMonths(6) >= DateTime.Now;

        //
        [Display(Name = "Copy Attachment")] public string? CopyAtt { get; set; }

        //
        [Display(Name = "Date Of Collect Attachment")]
        public string? DateOfCollectAtt { get; set; }

        //
        [Display(Name = "Bank State Attachment")]
        public string? BankStateAtt { get; set; }

        //
        [Display(Name = "Copy Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public IFormFile? CopyAttachment { get; set; }

        //
        [Display(Name = "Date Of Collect Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public IFormFile? DateOfCollectAttachment { get; set; }

        //
        [Display(Name = "Bank State Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public IFormFile? BankStateAttachment { get; set; }
    }
}
