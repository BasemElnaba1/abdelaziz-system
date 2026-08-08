using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Salary
{
    public class CreateSalariesViewModel
    {
        [Required]
        public decimal Percentage { get; set; }
        [Required]
        public int BankAccountsId { get; set; }


    }
}