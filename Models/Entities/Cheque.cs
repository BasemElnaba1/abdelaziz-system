using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities
{
    [Table("Cheque")]
    public class Cheque : BaseModel, IConcurrencyTracked
    {
        public Guid Version { get; set; } = Guid.NewGuid();
        public string BankName { get; set; }
        public string ChequeNo { get; set; }
        [DataType(DataType.Date)]
        public DateTime ReceivedDate { get; set; }
        [DataType(DataType.Date)]
        public DateTime? DateInsideAccount { get; set; }
        [DataType(DataType.Date)]
        public DateTime? DateOfCollect { get; set; }
        public decimal Amount { get; set; }
        public string CopyAtt { get; set; }
        public string DateOfCollectAtt { get; set; }
        public string ReturnProofAtt { get; set; } = string.Empty;
        public string BankStateAtt { get; set; }

        public ChequeStatus Status { get; set; } = ChequeStatus.Received;

        [DataType(DataType.Date)]
        public DateTime? ReturnedDate { get; set; }

        public string ReturnReason { get; set; } = string.Empty;

        public decimal BounceFee { get; set; } = 0m;

        [StringLength(1000)]
        public string ReturnNotes { get; set; } = string.Empty;

        public int DepositAttemptCount { get; set; } = 0;

        [ForeignKey(nameof(OriginalCheque))]
        public int? OriginalChequeId { get; set; }

        public Cheque? OriginalCheque { get; set; }

        public ICollection<Cheque> ReplacementCheques { get; set; } = new List<Cheque>();

        public ICollection<ChequeSettlement> Settlements { get; set; } = new List<ChequeSettlement>();

        [ForeignKey(nameof(BankAccounts))]
        public int? BankAccountsId { get; set; }

        public BankAccounts? BankAccounts { get; set; }

        [ForeignKey(nameof(BankBatch))]
        public int? ChequeBankBatchId { get; set; }

        public ChequeBankBatch? BankBatch { get; set; }
    }
}
