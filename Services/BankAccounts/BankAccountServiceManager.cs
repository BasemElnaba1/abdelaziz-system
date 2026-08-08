using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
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

        public BankAccountServiceManager()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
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

        public IEnumerable<ViewAccountViewModel> GetAllAccountsByOwnerId(int id)
        {
            return _unitOfWork.BankAccountRepository.GetAllByOwnerId(id).Select(l => l.BankAccountModelToViewModel());
        }

        public void Create(CreateBankAccountViewModel viewModel)
        {
            if (!_unitOfWork.BankAccountRepository.IsNameExist(viewModel.AccountName.Trim()))
            {
                _unitOfWork.BankAccountRepository.Add(viewModel.BankAccountViewModelToModel());
                _unitOfWork.CommitChanges();
            }
        }

        public ViewAccountViewModel Get(int id)
        {
            return _unitOfWork.BankAccountRepository.Get(id)?.BankAccountModelToViewModel();
        }

        public void Edit(EditBankAccountViewModel viewModel)
        {
            var currentBankAccount = _unitOfWork.BankAccountRepository.Get(viewModel.Id);
            if (currentBankAccount != null)
            {
                currentBankAccount.AccountName = viewModel.AccountName;
                currentBankAccount.AccountValue = viewModel.AccountValue;
                _unitOfWork.BankAccountRepository.Edit(currentBankAccount);
                _unitOfWork.CommitChanges();
            }
        }

        public IEnumerable<ViewAccountViewModel> GetAllAccountsIncludeOwner()
        {

            var listOfAccounts = _unitOfWork.BankAccountRepository.GetAllIncludeOwner();
            var returnListOfAccount=new List<ViewAccountViewModel>();
            foreach (var account in listOfAccounts)
            {
                var temp = account.BankAccountModelToViewModel();
                temp.Owner = account.Owner.OwnerModelToViewModel();
                returnListOfAccount.Add(temp);
            }

            return returnListOfAccount;
        }

        public IEnumerable<BankAccountLog> GetHistoryFor(int id)
        {
            return _unitOfWork.BankAccountRepository.GetHistoryFor(id);
        }
    }
}