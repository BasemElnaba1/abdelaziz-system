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
        BankAccountStaffIndexViewModel GetIndexPage();
        BankAccountIndexViewModel GetAccountsPage();
        CreateBankAccountViewModel BuildCreateViewModel();
        CreateBankAccountViewModel? BuildCreateViewModelForProject(int projectId);
        bool Create(CreateBankAccountViewModel viewModel);
        ViewAccountViewModel? Get(int id);
        EditBankAccountViewModel? BuildEditViewModel(int id);
        EditBankAccountViewModel? BuildEditViewModelForProject(int id, int projectId);
        bool IsLinkedToProject(int accountId, int projectId);
        BankAccountDetailsViewModel? GetDetails(int id);
        BankAccountEditResult Edit(EditBankAccountViewModel viewModel);
        List<ViewAccountViewModel> GetAllAccountsWithSelectedProject(int projectId);
    }
}
