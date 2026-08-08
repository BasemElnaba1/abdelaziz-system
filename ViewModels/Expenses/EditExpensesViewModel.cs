using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public class EditExpensesViewModel
    {
        public int? SupplierContractId { get; set; }
        public int? RequestId { get; set; }
        public int SupplierId { get; set; }
        public int NoOfPayment { get; set; }
        public string Type { get; set; }
        public decimal Amount { get; set; }


    }
}