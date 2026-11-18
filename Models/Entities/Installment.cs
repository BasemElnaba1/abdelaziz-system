using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;


namespace HossamFullAuth.Models.Entities
{
    [Table("Installment")]
    public class Installment : BaseModel
    {
        [ForeignKey("Investment")]
        public int InvestmentId { get; set; }
        public Investment Investment { get; set; }

        public decimal Amount { get; set; }
        [DataType(DataType.Date)] public DateTime Date { get; set; }

        public InstallmentState State { get; set; }
        public bool RequiresBankAccountTransaction { get; set; }
        [ForeignKey("BankAccounts")] public int BankAccountsId { get; set; }

        public BankAccounts BankAccounts { get; set; }
        public string CheckAttachment { get; set; }
        public string ReceiptAttachment { get; set; }
    }
}
