using HossamFullAuth.Repositories;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System;
using HossamFullAuth.Data;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Core;

namespace HossamFullAuth.Services.Deposit
{
    public class DepositManagerService : IDepositManagerService
    {
        private  readonly IUnitOfWork _unitOfWork;
        public DepositManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
        }

        public void Edit(EditContractViewModel editContract, string serverPath)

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
                        currentDeposit.Cash.BankStateAtt = AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cash.BankStateAtt) ? AttachmentService.SaveImg(editContract.Deposit.Cash.BankStateAtt, serverPath, "Contract") : editContract.Deposit.Cash.BankState;
                        currentDeposit.Cash.UpdatedDate = DateTime.Now;
                        break;
                    case DepositType.Cheque:
                        currentDeposit.Cheque.BankName = editContract.Deposit.Cheque.BankName;
                        currentDeposit.Cheque.ChequeNo = editContract.Deposit.Cheque.ChequeNo;
                        currentDeposit.Cheque.ReceivedDate = editContract.Deposit.Cheque.ReceivedDate;
                        currentDeposit.Cheque.DateInsideAccount = editContract.Deposit.Cheque.DateInsideAccount;
                        currentDeposit.Cheque.DateOfCollect = editContract.Deposit.Cheque.DateOfCollect;
                        currentDeposit.Cheque.Amount = editContract.Deposit.Cheque.Amount;
                        currentDeposit.Cheque.CopyAtt = AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cheque.CopyAttachment) ? AttachmentService.SaveImg(editContract.Deposit.Cheque.CopyAttachment, serverPath, "Contract") : editContract.Deposit.Cheque.CopyAtt;
                        currentDeposit.Cheque.DateOfCollectAtt = AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cheque.DateOfCollectAttachment) ? AttachmentService.SaveImg(editContract.Deposit.Cheque.DateOfCollectAttachment, serverPath, "Contract") : editContract.Deposit.Cheque.DateOfCollectAtt;
                        currentDeposit.Cheque.BankStateAtt = AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cheque.BankStateAttachment) ? AttachmentService.SaveImg(editContract.Deposit.Cheque.BankStateAttachment, serverPath, "Contract") : editContract.Deposit.Cheque.BankStateAtt;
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
                        _unitOfWork.CashRepository.Remove(currentDeposit.Cash.Id);
                        _unitOfWork.CommitChanges();
                        break;
                    case DepositType.Cheque:
                        _unitOfWork.ChequeRepository.Remove(currentDeposit.Cheque.Id);
                        _unitOfWork.CommitChanges();
                        break;
                    case DepositType.ChequeWithOutDate:
                        _unitOfWork.ChequeWithOutDateRepository.Remove(currentDeposit.ChequeWithOutDate.Id);
                        _unitOfWork.CommitChanges();
                        break;
                
                }
                currentDeposit.DepositType = editContract.Deposit.DepositType;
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
                            BankStateAtt = AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cash.BankStateAtt) ? AttachmentService.SaveImg(editContract.Deposit.Cash.BankStateAtt, serverPath, "Contract") : editContract.Deposit.Cash.BankState,
                        });
                        _unitOfWork.CommitChanges();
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
                            DateInsideAccount = editContract.Deposit.Cheque.DateInsideAccount,
                            DateOfCollect = editContract.Deposit.Cheque.DateOfCollect,
                            Amount = editContract.Deposit.Cheque.Amount,
                            CopyAtt = AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cheque.CopyAttachment) ? AttachmentService.SaveImg(editContract.Deposit.Cheque.CopyAttachment, serverPath, "Contract") : editContract.Deposit.Cheque.CopyAtt,
                            DateOfCollectAtt = AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cheque.DateOfCollectAttachment) ? AttachmentService.SaveImg(editContract.Deposit.Cheque.DateOfCollectAttachment, serverPath, "Contract") : editContract.Deposit.Cheque.DateOfCollectAtt,
                            BankStateAtt = AttachmentService.CheckFileAbleToSave(editContract.Deposit.Cheque.BankStateAttachment) ? AttachmentService.SaveImg(editContract.Deposit.Cheque.BankStateAttachment, serverPath, "Contract") : editContract.Deposit.Cheque.BankStateAtt
                        });
                        _unitOfWork.CommitChanges();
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
                        currentDeposit.ChequeWithOutDateId = chequeWithOutDate.Id;
                        currentDeposit.ChequeWithOutDate = chequeWithOutDate;
                        break;

                }
                currentDeposit.UpdatedDate = DateTime.Now;
                _unitOfWork.DepositRepository.Edit(currentDeposit);
                _unitOfWork.CommitChanges();
            }

        }
        public DepositType CheckDepositType(int depositId) {
            return _unitOfWork.DepositRepository.Get(depositId).DepositType;
        }
    }
}