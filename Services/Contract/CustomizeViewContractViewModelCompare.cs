using System.Collections.Generic;
using HossamFullAuth.ViewModels.Contract;

namespace HossamFullAuth.Services.Contract
{
    public class CustomizeViewContractViewModelCompare : IEqualityComparer<CustomizeViewContractViewModel>
    {
        public bool Equals(CustomizeViewContractViewModel x, CustomizeViewContractViewModel y)
        {
            return x != null && y != null && x.ContractId == y.ContractId;
        }

        public int GetHashCode(CustomizeViewContractViewModel obj)
        {
            return obj.ContractId;
        }
    }
}