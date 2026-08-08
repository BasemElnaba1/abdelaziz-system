using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using HossamFullAuth.ViewModels.Account;

namespace HossamFullAuth.Services.Accounts
{
    public interface IBankAccountServiceManager
    {
        List<ViewModels.Account.ViewAccountViewModel> GetAllAccounts();
        IEnumerable<ViewAccountViewModel> GetAllAccountsByOwnerId(int id);
        void Create(CreateBankAccountViewModel viewModel);
        ViewAccountViewModel Get(int id);
        void Edit(EditBankAccountViewModel viewModel);
        IEnumerable<ViewAccountViewModel> GetAllAccountsIncludeOwner();
        IEnumerable<Models.Log.BankAccountLog> GetHistoryFor(int id);
    }
}
