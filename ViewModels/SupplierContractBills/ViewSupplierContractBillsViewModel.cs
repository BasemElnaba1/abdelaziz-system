using HossamFullAuth.ViewModels.SupplierContractViewModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.SupplierContractBills
{
    public class ViewSupplierContractBillsViewModel
    {
        public decimal Amount { get; set; }
        public DateTime Date { get; set; }
        public string State { get; set; }
        public string ApprovalAtt { get; set; }
        public  ViewSupplierContractViewModel SupplierContract { get; set; }
    }
}