using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace HossamFullAuth.Models.Entities
{
    public class Salaries : BaseModel
    {
        public decimal Ammount { get; set; }
        public string State { get; set; }
        public bool RequiresBankAccountTransaction { get; set; }

        [DataType(DataType.Date)]
        public DateTime Date { get; set; }

        public decimal Percentage { get; set; }


        //relation

        [ForeignKey("BankAccounts")]
        public int BankAccountsId { get; set; }
        public BankAccounts BankAccounts { get; set; }

        [ForeignKey("Employee")]
        public int EmployeeId { get; set; }
        public Employee Employee { get; set; }
    }
}
