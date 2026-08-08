using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.Salary;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Employee
{
    public class CreateEmployeeViewModel
    {
        [Required]
        public decimal Salary { get; set; }
        [Required]

        public string PhoneNumber { get; set; }
        [Required]

        public string Name { get; set; }
        public List<CreateSalariesViewModel> Accounts { get; set; }
    }
}