using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Contract;

namespace HossamFullAuth.Services.Deposit
{
    public interface IDepositManagerService
    {
        void Edit(EditContractViewModel deposit, string serverPath);
        DepositType CheckDepositType(int depositId);

    }
}
