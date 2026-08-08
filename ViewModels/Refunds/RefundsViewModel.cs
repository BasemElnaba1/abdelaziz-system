using System;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Cash;
using HossamFullAuth.ViewModels.Cheque;
using HossamFullAuth.ViewModels.Termination;
using HossamFullAuth.ViewModels.Transfer;

namespace HossamFullAuth.ViewModels.Refunds
{
    public class ViewRefundsViewModel
    {
        public int Id { get; set; }
        //
        [Display(Name = "Date")]
        [DataType(DataType.Date)]
        public DateTime Date { get; set; }
        //
        [Display(Name = "Amount")]
        public decimal Amount { get; set; }
        //
        [Display(Name = "Payment Type")]
        public PaymentType Type { get; set; }
        //---------------
        [Display(Name = "Termination")]
        public int TerminationId { get; set; }
        [Display(Name = "Termination")]
        public ViewTerminationViewModel Termination { get; set; }
        //----------------
        [Display(Name = "Cheque")]
        public int? ChqeueId { get; set; }
        [Display(Name = "Cheque")]
        public  ViewChequeViewModel Chqeue { get; set; }
        //---------------

        [Display(Name = "Transfer")]
        public int? TransferId { get; set; }
        [Display(Name = "Transfer")]
        public ViewTransferViewModel Transfer { get; set; }
        //---------------

        [Display(Name = "Cash")]
        public int? CashId { get; set; }
        [Display(Name = "Cash")]
        public ViewCashViewModel Cash { get; set; }
    }
}