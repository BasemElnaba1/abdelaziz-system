using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Models.Log;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Account;

namespace HossamFullAuth.Services.Accounts
{
    public class BankAccountServiceManager : IBankAccountServiceManager
    {
        private readonly IUnitOfWork _unitOfWork;

        public BankAccountServiceManager(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public List<ViewAccountViewModel> GetAllAccounts()
        {
            var accounts = _unitOfWork.BankAccountRepository.GetAllNotDeleted();
            List<ViewAccountViewModel> vmList = new List<ViewAccountViewModel>();

            foreach (var item in accounts)
            {
                vmList.Add(new ViewAccountViewModel
                {
                    Id = item.Id,
                    AccountName = item.AccountName,
                    AccountValue = item.AccountValue
                });
            }

            return vmList;
        }

        public BankAccountIndexViewModel? GetAccountsPage(int ownerId)
        {
            var owner = _unitOfWork.OwnerRepository.Get(ownerId);
            if (owner == null)
            {
                return null;
            }

            var accounts = _unitOfWork.BankAccountRepository.GetAllByOwnerId(ownerId)
                .Select(account =>
                {
                    var model = account.BankAccountModelToViewModel();
                    model.OwnerName = owner.Name;
                    return model;
                })
                .ToList();
            return new BankAccountIndexViewModel(ownerId, owner.Name, accounts);
        }

        public IEnumerable<ViewAccountViewModel> GetAllAccountsByOwnerId(int id)
        {
            return _unitOfWork.BankAccountRepository.GetAllByOwnerId(id)
                .Select(account => account.BankAccountModelToViewModel())
                .ToList();
        }

        public CreateBankAccountViewModel? BuildCreateViewModel(int ownerId)
        {
            var owner = _unitOfWork.OwnerRepository.Get(ownerId);
            return owner == null
                ? null
                : new CreateBankAccountViewModel
                {
                    OwnerId = ownerId,
                    OwnerName = owner.Name
                };
        }

        public bool Create(CreateBankAccountViewModel viewModel)
        {
            var owner = _unitOfWork.OwnerRepository.Get(viewModel.OwnerId);
            if (owner == null || _unitOfWork.BankAccountRepository.IsNameExist(viewModel.AccountName.Trim()))
            {
                return false;
            }

            var currentUser = ApplicationUserService.GetUser();
            if (currentUser == null)
            {
                return false;
            }

            var account = viewModel.BankAccountViewModelToModel();
            account.Id = 0;
            account.CreatedByUser = currentUser.Id;
            account.UpdatedByUser = currentUser.Id;
            _unitOfWork.BankAccountRepository.Add(account);
            _unitOfWork.CommitChanges();
            return true;
        }

        public ViewAccountViewModel? Get(int id)
        {
            var account = _unitOfWork.BankAccountRepository.Get(id);
            if (account == null)
            {
                return null;
            }

            var model = account.BankAccountModelToViewModel();
            model.OwnerName = account.Owner?.Name
                ?? _unitOfWork.OwnerRepository.Get(account.OwnerId)?.Name
                ?? $"Owner #{account.OwnerId:D5}";
            return model;
        }

        public bool Edit(EditBankAccountViewModel viewModel)
        {
            var currentBankAccount = _unitOfWork.BankAccountRepository.Get(viewModel.Id);
            if (currentBankAccount == null)
            {
                return false;
            }

            currentBankAccount.AccountName = viewModel.AccountName;
            currentBankAccount.AccountValue = viewModel.AccountValue;
            _unitOfWork.BankAccountRepository.Edit(currentBankAccount);
            _unitOfWork.CommitChanges();
            return true;
        }

        public IEnumerable<ViewAccountViewModel> GetAllAccountsIncludeOwner()
        {

            var listOfAccounts = _unitOfWork.BankAccountRepository.GetAllIncludeOwner();
            var returnListOfAccount=new List<ViewAccountViewModel>();
            foreach (var account in listOfAccounts)
            {
                var temp = account.BankAccountModelToViewModel();
                temp.Owner = account.Owner?.OwnerModelToViewModel();
                temp.OwnerName = account.Owner?.Name ?? string.Empty;
                returnListOfAccount.Add(temp);
            }

            return returnListOfAccount;
        }

        public IEnumerable<BankAccountLog> GetHistoryFor(int id)
        {
            return _unitOfWork.BankAccountRepository.GetHistoryFor(id);
        }

        public List<ViewAccountViewModel> GetAllAccountsWithSelectedProject(int projectId)
        {
            var accounts = GetAllAccounts();
            var selectedAccountId = _unitOfWork.ProjectRepository.Get(projectId)?.BankAccountsId;
            var selectedAccount = accounts.FirstOrDefault(account => account.Id == selectedAccountId);
            if (selectedAccount != null)
            {
                selectedAccount.Selected = true;
            }

            return accounts;
        }
    }
}
