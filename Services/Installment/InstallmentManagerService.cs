using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Installment;
using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Core;

namespace HossamFullAuth.Services.Installment
{
    public class InstallmentManagerService : IInstallmentManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public InstallmentManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
        }

        public bool CreateNew(CreateInstallmentViewModel newInstallment)
        {
            var tempInstallment = newInstallment.InstallmentViewModelToModel();
            _unitOfWork.InstallmentRepository.Add(tempInstallment);
            _unitOfWork.CommitChanges();
            return true;
        }

        public bool Delete(int id)
        {
            _unitOfWork.InstallmentRepository.Remove(id);
            return _unitOfWork.CommitChanges() > 0;
        }

        public IEnumerable<CustomizeInstallmentViewModel> GetAllInstallmentsToJson()
        {
            return _unitOfWork.InstallmentRepository.GetAllInstallmentsToJson()
                .Select(l => l.CustomizeViewInstallmentViewModel()).ToList();
        }

        public ViewInstallmentViewModel GetIncludeAll(int id)
        {
            var installment = _unitOfWork.InstallmentRepository.GetIncludeAll(id);
            if (installment != null)
            {
                var installmentViewModel = installment.InstallmentModelToViewModel();
                installmentViewModel.BankAccounts = installment.BankAccounts.BankAccountModelToViewModel();
                installmentViewModel.Investment = installment.Investment.InvestmentModelToViewModel();
                installmentViewModel.Investment.BankAccounts =
                    installment.Investment.BankAccounts.BankAccountModelToViewModel();
                installmentViewModel.Investment.Owner = installment.Investment.Owner.OwnerModelToViewModel();
                installmentViewModel.BankAccounts.Owner = installment.BankAccounts.Owner.OwnerModelToViewModel();
                return installmentViewModel;
            }

            return null;
        }

        public void Pay(ViewInstallmentViewModel installment, string mapPath)
        {
            var currentInstallment = _unitOfWork.InstallmentRepository.Get(installment.Id);
            currentInstallment.BankAccountsId = installment.BankAccountsId;
            currentInstallment.CheckAttachment = AttachmentService.CheckFileAbleToSave(installment.CheckAtt)
                ? AttachmentService.SaveImg(installment.CheckAtt, mapPath, "Investment")
                : null;
            currentInstallment.ReceiptAttachment = AttachmentService.CheckFileAbleToSave(installment.ReceiptAtt)
                ? AttachmentService.SaveImg(installment.ReceiptAtt, mapPath, "Investment")
                : null;
            currentInstallment.State = InstallmentState.Clear;
            _unitOfWork.InstallmentRepository.Edit(currentInstallment);
            _unitOfWork.CommitChanges();
            var bankAccount = _unitOfWork.BankAccountRepository.Get(installment.BankAccountsId);
            bankAccount.AccountValue = bankAccount.AccountValue - installment.Amount;
            _unitOfWork.BankAccountRepository.Edit(bankAccount);
            _unitOfWork.CommitChanges();
        }

        public bool Check(int installmentId, int installmentBankAccountsId)
        {
            var currentInstallment = _unitOfWork.InstallmentRepository.Get(installmentId);
            var bankAccount = _unitOfWork.BankAccountRepository.Get(installmentBankAccountsId);
            if (currentInstallment == null || bankAccount == null)
            {
                return false;
            }
            else
            {
                if (currentInstallment.Amount < bankAccount.AccountValue)
                {
                    return true;
                }
                else
                {
                    return false;
                }
            }
        }

        public void Edit(ViewInstallmentViewModel installment, string mapPath)
        {
            var currentInstallment = _unitOfWork.InstallmentRepository.Get(installment.Id);
            int bankAccountsId = currentInstallment.BankAccountsId;
            currentInstallment.BankAccountsId = installment.BankAccountsId;
            currentInstallment.CheckAttachment = AttachmentService.CheckFileAbleToSave(installment.CheckAtt)
                ? AttachmentService.SaveImg(installment.CheckAtt, mapPath, "Investment")
                : currentInstallment.CheckAttachment;
            currentInstallment.ReceiptAttachment = AttachmentService.CheckFileAbleToSave(installment.ReceiptAtt)
                ? AttachmentService.SaveImg(installment.ReceiptAtt, mapPath, "Investment")
                : currentInstallment.ReceiptAttachment;
            _unitOfWork.InstallmentRepository.Edit(currentInstallment);
            _unitOfWork.CommitChanges();
            var bankAccount = _unitOfWork.BankAccountRepository.Get(installment.BankAccountsId);
            bankAccount.AccountValue = bankAccount.AccountValue - installment.Amount;
            var oldAccount = _unitOfWork.BankAccountRepository.Get(bankAccountsId);
            oldAccount.AccountValue = oldAccount.AccountValue + installment.Amount;
            _unitOfWork.BankAccountRepository.Edit(bankAccount);
            _unitOfWork.BankAccountRepository.Edit(oldAccount);
            _unitOfWork.CommitChanges();

        }

        public ViewInstallmentViewModel Get(int id)
        {
            return _unitOfWork.InstallmentRepository.Get(id)?.InstallmentModelToViewModel();
        }

        public List<ViewInstallmentViewModel> GetAllInstallments()
        {
            return _unitOfWork.InstallmentRepository.GetRecentInstallments()
                .Select(l => l.InstallmentModelToViewModel()).ToList();
        }
    }
}