using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Investment;
using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Services.Core;

namespace HossamFullAuth.Services.Investment
{
    public class InvestmentManagerService : IInvestmentManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public InvestmentManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
        }

        public bool CreateNew(CreateInvestmentViewModel newInvestment)
        {
            var tempInvestment = newInvestment.InvestmentViewModelToModel();
            tempInvestment.Installments =
                newInvestment.Installments.Select(l => l.InstallmentViewModelToModel()).ToList();
            _unitOfWork.InvestmentRepository.Add(tempInvestment);
            _unitOfWork.CommitChanges();
            return true;
        }

        public bool Delete(int id)
        {
            _unitOfWork.InvestmentRepository.Remove(id);
            return _unitOfWork.CommitChanges() > 0;
        }

        public ViewInvestmentViewModel GetIncludeAll(int id)
        {
            var temp = _unitOfWork.InvestmentRepository.GetIncludeAll(id);
            if (temp != null)
            {
                temp.Installments = _unitOfWork.InstallmentRepository.GetAllByInvestment(id);
                var tempViewModel = temp.InvestmentModelToViewModel();
                tempViewModel.Owner = temp.Owner.OwnerModelToViewModel();
                tempViewModel.BankAccounts = temp.BankAccounts.BankAccountModelToViewModel();
                foreach (var installments in temp.Installments)
                {
                    var tempInstallments = installments.InstallmentModelToViewModel();
                    tempInstallments.BankAccounts = installments.BankAccounts.BankAccountModelToViewModel();
                    tempViewModel.Installments.Add(tempInstallments);
                }
                 temp.Installments.Select(l => l.InstallmentModelToViewModel()).ToList();
                return tempViewModel;
            }

            return null;
        }

        public void Edit(EditInvestmentViewModel investment)
        {
            var currentInvestment = _unitOfWork.InvestmentRepository.Get(investment.Id);
            currentInvestment.Amount = investment.Amount;
            currentInvestment.BankAccountsId = investment.BankAccountsId;
            currentInvestment.Name = investment.Name;
            currentInvestment.NoOfInstallments = investment.NoOfInstallments;
            currentInvestment.OwnerId = investment.OwnerId;
            currentInvestment.UpdatedDate = DateTime.Now;
            _unitOfWork.InvestmentRepository.Edit(currentInvestment);
            _unitOfWork.CommitChanges();
        }

        public ViewInvestmentViewModel Get(int id)
        {
            return _unitOfWork.InvestmentRepository.Get(id)?.InvestmentModelToViewModel();
        }

        public List<ViewInvestmentViewModel> GetAllInvestments()
        {
            var listOfInvestments = _unitOfWork.InvestmentRepository.GetRecentInvestments().ToList();

            var listOfInvestmentsViewModel=new List<ViewInvestmentViewModel>();
            foreach (var item in listOfInvestments)
            {
                var temp = item.InvestmentModelToViewModel();
                temp.Owner = item.Owner.OwnerModelToViewModel();
                temp.BankAccounts = item.BankAccounts.BankAccountModelToViewModel();
                listOfInvestmentsViewModel.Add(temp);
            }

            return listOfInvestmentsViewModel;
        }
    }
}