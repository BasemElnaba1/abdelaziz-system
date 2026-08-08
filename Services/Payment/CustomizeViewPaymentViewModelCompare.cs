using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Payment;

namespace HossamFullAuth.Services.Payment
{
    public class CustomizeViewPaymentViewModelCompare : IEqualityComparer<CustomizeViewPaymentViewModel>
    {
        public bool Equals(CustomizeViewPaymentViewModel x, CustomizeViewPaymentViewModel y)
        {
            return x != null && y != null && x.ContractId == y.ContractId;
        }

        public int GetHashCode(CustomizeViewPaymentViewModel obj)
        {
            return obj.ContractId;
        }
    }
}