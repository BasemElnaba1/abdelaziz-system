using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Cash;
using HossamFullAuth.ViewModels.Cheque;
using HossamFullAuth.ViewModels.ChequeWithOutDate;
using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Deposit
{
    public class ViewDepositViewModel
    {
        public int Id { get; set; }
        [Display(Name = "Deposit Type")]
        public DepositType DepositType { get; set; }

        //******************
        public int? CashId { get; set; }
        public ViewCashViewModel? Cash { get; set; }


        //******************
        public int? ChequeWithOutDateId { get; set; }
        public ViewChequeWithOutDateViewModel? ChequeWithOutDate { get; set; }

        //******************
        public int? ChequeId { get; set; }
        public ViewChequeViewModel? Cheque { get; set; }

        [Display(Name = "Is Reforms Take Inside Account")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        // ReSharper disable once RedundantDefaultMemberInitializer
        public bool InsideAccount { get; set; } = false;
        //الاصلاحات
        [Display(Name = "Reforms")]
        // ReSharper disable once RedundantDefaultMemberInitializer
        public decimal Reforms { get; set; } = 0;

    }
}
