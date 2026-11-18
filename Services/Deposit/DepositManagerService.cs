using HossamFullAuth.Repositories;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System;
using HossamFullAuth.Data;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FileStorage;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Data;

namespace HossamFullAuth.Services.Deposit
{
    public class DepositManagerService : IDepositManagerService
    {
        private  readonly IUnitOfWork _unitOfWork;
        private readonly IFileStorageService _fileStorageService;
        private readonly ILogger<DepositManagerService> _logger;
        public DepositManagerService(
            IUnitOfWork unitOfWork,
            IFileStorageService fileStorageService,
            ILogger<DepositManagerService> logger)
        {
            _unitOfWork = unitOfWork;
            _fileStorageService = fileStorageService;
            _logger = logger;
        }

        public void Edit(EditContractViewModel editContract, string serverPath)
        {
            var savedFiles = new List<string>();
            using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                EditCore(editContract, savedFiles);
                transaction.Commit();
            }
            catch (Exception exception)
            {
                transaction.Rollback();
                foreach (var storageKey in savedFiles)
                    _fileStorageService.Delete(storageKey);
                _logger.LogError(exception,
                    "Deposit conversion rolled back for deposit {DepositId}", editContract.DepositId);
                throw;
            }
        }

        private void EditCore(EditContractViewModel editContract, ICollection<string> savedFiles)
        {
            bool falg = false;
            DepositType type = CheckDepositType(editContract.DepositId);
            if (type == editContract.Deposit.DepositType)
            {
                falg = true;
            }
            var currentDeposit = _unitOfWork.DepositRepository.Get(editContract.DepositId);
            if (falg)
            {
                //edit
                switch (editContract.Deposit.DepositType)
                {
                    case DepositType.Cash:
                        currentDeposit.Cash.ReceivedDate = editContract.Deposit.Cash.ReceivedDate;
                        currentDeposit.Cash.DateInsideAccount = editContract.Deposit.Cash.DateInsideAccount;
                        currentDeposit.Cash.Amount = editContract.Deposit.Cash.Amount;
                        currentDeposit.Cash.BankStateAtt = SaveOptional(editContract.Deposit.Cash.BankStateAtt, editContract.Deposit.Cash.BankState, savedFiles);
                        currentDeposit.Cash.UpdatedDate = DateTime.Now;
                        break;
                    case DepositType.Cheque:
                        currentDeposit.Cheque.BankName = editContract.Deposit.Cheque.BankName;
                        currentDeposit.Cheque.ChequeNo = editContract.Deposit.Cheque.ChequeNo;
                        currentDeposit.Cheque.ReceivedDate = editContract.Deposit.Cheque.ReceivedDate;
                        currentDeposit.Cheque.Amount = editContract.Deposit.Cheque.Amount;
                        currentDeposit.Cheque.CopyAtt = SaveOptional(editContract.Deposit.Cheque.CopyAttachment, editContract.Deposit.Cheque.CopyAtt, savedFiles);
                        currentDeposit.Cheque.DateOfCollectAtt = SaveOptional(editContract.Deposit.Cheque.DateOfCollectAttachment, editContract.Deposit.Cheque.DateOfCollectAtt, savedFiles);
                        currentDeposit.Cheque.BankStateAtt = SaveOptional(editContract.Deposit.Cheque.BankStateAttachment, editContract.Deposit.Cheque.BankStateAtt, savedFiles);
                        currentDeposit.Cheque.UpdatedDate = DateTime.Now;
                        break;
                    case DepositType.ChequeWithOutDate:
                        currentDeposit.ChequeWithOutDate.Amount = editContract.Deposit.ChequeWithOutDate.Amount;
                        currentDeposit.ChequeWithOutDate.UpdatedDate = DateTime.Now;
                        break;

                }
                currentDeposit.UpdatedDate = DateTime.Now;
                _unitOfWork.DepositRepository.Edit(currentDeposit);
                _unitOfWork.CommitChanges();
            }
            else
            {
                switch (type)
                {
                    case DepositType.Cash:
                        _unitOfWork.CashRepository.SoftDelete(currentDeposit.Cash.Id);
                        break;
                    case DepositType.Cheque:
                        _unitOfWork.ChequeRepository.SoftDelete(currentDeposit.Cheque.Id);
                        break;
                    case DepositType.ChequeWithOutDate:
                        _unitOfWork.ChequeWithOutDateRepository.SoftDelete(currentDeposit.ChequeWithOutDate.Id);
                        break;
                
                }
                //create
                switch (editContract.Deposit.DepositType)
                {
                    case DepositType.Cash:
                        var cash = _unitOfWork.CashRepository.Add(new Cash
                        {
                            Id = 0,
                            ReceivedDate = editContract.Deposit.Cash.ReceivedDate,
                            DateInsideAccount = editContract.Deposit.Cash.DateInsideAccount,
                            Amount = editContract.Deposit.Cash.Amount,
                            BankStateAtt = SaveOptional(editContract.Deposit.Cash.BankStateAtt, editContract.Deposit.Cash.BankState, savedFiles),
                        });
                        _unitOfWork.CommitChanges();
                        ClearDepositMethods(currentDeposit);
                        currentDeposit.DepositType = DepositType.Cash;
                        currentDeposit.CashId = cash.Id;
                        currentDeposit.Cash = cash;
                        break;
                    case DepositType.Cheque:
                        var cheque = _unitOfWork.ChequeRepository.Add(new Cheque
                        {
                            Id = 0,
                            BankName = editContract.Deposit.Cheque.BankName,
                            ChequeNo = editContract.Deposit.Cheque.ChequeNo,
                            ReceivedDate = editContract.Deposit.Cheque.ReceivedDate,
                            Amount = editContract.Deposit.Cheque.Amount,
                            CopyAtt = SaveOptional(editContract.Deposit.Cheque.CopyAttachment, editContract.Deposit.Cheque.CopyAtt, savedFiles),
                            DateOfCollectAtt = SaveOptional(editContract.Deposit.Cheque.DateOfCollectAttachment, editContract.Deposit.Cheque.DateOfCollectAtt, savedFiles),
                            BankStateAtt = SaveOptional(editContract.Deposit.Cheque.BankStateAttachment, editContract.Deposit.Cheque.BankStateAtt, savedFiles)
                        });
                        _unitOfWork.CommitChanges();
                        ClearDepositMethods(currentDeposit);
                        currentDeposit.DepositType = DepositType.Cheque;
                        currentDeposit.ChequeId = cheque.Id;
                        currentDeposit.Cheque = cheque;
                        break;
                    case DepositType.ChequeWithOutDate:
                        var chequeWithOutDate = _unitOfWork.ChequeWithOutDateRepository.Add(new ChequeWithOutDate
                        {
                            Id = 0,
                            Amount = editContract.Deposit.ChequeWithOutDate.Amount
                        });
                        _unitOfWork.CommitChanges();
                        ClearDepositMethods(currentDeposit);
                        currentDeposit.DepositType = DepositType.ChequeWithOutDate;
                        currentDeposit.ChequeWithOutDateId = chequeWithOutDate.Id;
                        currentDeposit.ChequeWithOutDate = chequeWithOutDate;
                        break;

                }
                currentDeposit.UpdatedDate = DateTime.Now;
                _unitOfWork.DepositRepository.Edit(currentDeposit);
                _unitOfWork.CommitChanges();
            }

        }

        private static void ClearDepositMethods(Models.Entities.Deposit deposit)
        {
            deposit.CashId = null;
            deposit.Cash = null!;
            deposit.ChequeId = null;
            deposit.Cheque = null!;
            deposit.ChequeWithOutDateId = null;
            deposit.ChequeWithOutDate = null!;
        }

        public DepositType CheckDepositType(int depositId) {
            return _unitOfWork.DepositRepository.Get(depositId).DepositType;
        }

        private string SaveOptional(
            IFormFile? file,
            string? existingStorageKey,
            ICollection<string> savedFiles)
        {
            if (file == null)
                return existingStorageKey ?? string.Empty;

            var storageKey = _fileStorageService.Save(file, "deposits");
            savedFiles.Add(storageKey);
            return storageKey;
        }
    }
}
