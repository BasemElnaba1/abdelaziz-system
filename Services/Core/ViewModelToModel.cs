using System.Linq;
using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.ApplicationLog;
using HossamFullAuth.ViewModels.Cash;
using HossamFullAuth.ViewModels.Cheque;
using HossamFullAuth.ViewModels.ChequeWithOutDate;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Deposit;
using HossamFullAuth.ViewModels.Installment;
using HossamFullAuth.ViewModels.Investment;
using HossamFullAuth.ViewModels.MultiUnit;
using HossamFullAuth.ViewModels.Owner;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.TaxPayment;
using HossamFullAuth.ViewModels.TaxSetting;
using HossamFullAuth.ViewModels.Tenant;
using HossamFullAuth.ViewModels.TenantIdentification;
using HossamFullAuth.ViewModels.Termination;
using HossamFullAuth.ViewModels.Unit;
using HossamFullAuth.ViewModels.UnitHistory;

namespace HossamFullAuth.Services.Core
{
    public static class ViewModelToModel
    {
        public static Models.ApplicationLog ApplicationLogViewModelToModel(this ApplicationLogViewModel log)
        {
            return new Models.ApplicationLog
            {
                Description = log.Description,
                Data = log.Data,
                Url = log.Url,
                Ip = log.Ip,
                Id = log.Id,
                Title = log.Title,
            };
        }

        public static Models.Entities.MultiUnit MultiUnitViewModelToModel(this ViewMultiUnitViewModel viewModel)
        {
            return new Models.Entities.MultiUnit()
            {
                ContractId = viewModel.ContractId,
                Id = viewModel.Id,
                UnitId = viewModel.UnitId,

            };
        }

        public static Models.Entities.Investment InvestmentViewModelToModel(this ViewInvestmentViewModel viewModel)
        {
            return new Models.Entities.Investment()
            {
                Amount = viewModel.Amount,
                BankAccountsId = viewModel.BankAccountsId,
                Id = viewModel.Id,
                OwnerId = viewModel.OwnerId,
                Name = viewModel.Name,
                NoOfInstallments = viewModel.NoOfInstallments
            };
        }

        public static Models.Entities.Installment InstallmentViewModelToModel(this ViewInstallmentViewModel viewModel)
        {
            return new Models.Entities.Installment()
            {
                Id = viewModel.Id,
                Date = viewModel.Date,
                State = viewModel.State,
                Amount = viewModel.Amount,
                BankAccountsId = viewModel.BankAccountsId,
                CheckAttachment = viewModel.CheckAttachment,
                InvestmentId = viewModel.InvestmentId,
                ReceiptAttachment = viewModel.ReceiptAttachment
            };
        }

        public static Models.Entities.BankAccounts BankAccountViewModelToModel(this ViewAccountViewModel viewModel)
        {
            return new Models.Entities.BankAccounts()
            {
                Id =viewModel.Id,
                AccountName = viewModel.AccountName,
                AccountValue = viewModel.AccountValue,
                OwnerId = viewModel.OwnerId 
            };
        }

        public static Models.Entities.Tax TaxViewModelToModel(
            this ViewTaxSettingViewModel taxSettings)
        {
            return new Models.Entities.Tax()
            {
                Id = taxSettings.Id,
                OwnerId = taxSettings.OwnerId,
                From = taxSettings.From,
                To = taxSettings.To
            };
        }
        public static Models.Entities.TaxPayment TaxPaymentViewModelToModel(
            this ViewTaxPaymentViewModel taxesPayments)
        {
            return new Models.Entities.TaxPayment()
            {
                Id =taxesPayments.Id,
                Amount = taxesPayments.Amount,
                IsPay = taxesPayments.IsPay,
                IsPayDate = taxesPayments.IsPayDate,
                OwnerId = taxesPayments.OwnerId,
                PaymentFormDate = taxesPayments.PaymentFormDate,
                PaymentToDate = taxesPayments.PaymentToDate,
                TaxAttachment = taxesPayments.TaxAtt
            };
        }

        public static Models.Entities.UnitHistory UnitHistoryViewModelToModel(
            this ViewUnitHistoryViewModel unitHistoryViewModel)
        {
            return new Models.Entities.UnitHistory()
            {
                Id = unitHistoryViewModel.Id,
                Date = unitHistoryViewModel.Date,
                State = unitHistoryViewModel.State,
                UnitId = unitHistoryViewModel.UnitId,
            };
        }

        public static Models.Entities.Owner OwnerViewModelToModel(this ViewOwnerViewModel owner)
        {
            return new Models.Entities.Owner
            {
                Id = owner.Id,
                Name = owner.Name,
                PhoneNo = owner.PhoneNumber,
                Address = owner.Address,
                OfficeNumber = owner.OfficeNumber,
                TrnNo = owner.TrnNo,
            };
        }

        public static Models.Entities.ChequeWithOutDate ChequeWithOutDateViewModelToModel(
            this ViewChequeWithOutDateViewModel chequeWithOutDate)
        {
            return new Models.Entities.ChequeWithOutDate
            {
                Id = chequeWithOutDate.Id,
                Amount = chequeWithOutDate.Amount
            };
        }

        public static Models.Entities.Cheque ChequeViewModelToModel(this ViewChequeViewModel cheque)
        {
            return new Models.Entities.Cheque
            {
                Id = cheque.Id,
                Amount = cheque.Amount,
                BankStateAtt = cheque.BankStateAtt,
                DateInsideAccount = cheque.DateInsideAccount,
                ReceivedDate = cheque.ReceivedDate,
                BankName = cheque.BankName,
                ChequeNo = cheque.ChequeNo,
                CopyAtt = cheque.CopyAtt,
                DateOfCollect = cheque.DateOfCollect,
                DateOfCollectAtt = cheque.DateOfCollectAtt
            };
        }

        public static Models.Entities.Termination TerminationViewModelToModel(this ViewTerminationViewModel termination)
        {
            return new Models.Entities.Termination
            {
                Id = termination.Id,
                AddcAtt = termination.ADDC,
                Date = termination.Date,
                ContractId = termination.ContractId,
                LetterAtt = termination.Letter,
                PaymentApprovalAtt = termination.PaymentApproval,
                TawtheeqAtt = termination.Tawtheeq,
                TerminationDetails = termination.TerminationDetails,
            };
        }

        public static Models.Entities.Cash CashViewModelToModel(this ViewCashViewModel cash)
        {
            return new Models.Entities.Cash
            {
                Id = cash.Id,
                Amount = cash.Amount,
                BankStateAtt = cash.BankState,
                DateInsideAccount = cash.DateInsideAccount,
                ReceivedDate = cash.ReceivedDate,
                DepositRecAtt = cash.DepositRec
            };
        }

        public static Models.Entities.Deposit DepositViewModelToModel(this ViewDepositViewModel deposit)
        {
            var tempdeposit = new Models.Entities.Deposit
            {
                DepositType = deposit.DepositType,
                Id = deposit.Id,
            };
            switch (deposit.DepositType)
            {
                case Models.Enums.DepositType.Cash:
                    tempdeposit.CashId = deposit.Cash.Id;
                    tempdeposit.Cash = deposit.Cash.CashViewModelToModel();
                    break;
                case Models.Enums.DepositType.Cheque:
                    tempdeposit.ChequeId = deposit.Cheque.Id;
                    tempdeposit.Cheque = deposit.Cheque.ChequeViewModelToModel();
                    break;
                case Models.Enums.DepositType.ChequeWithOutDate:
                    tempdeposit.ChequeWithOutDateId = deposit.ChequeWithOutDate.Id;
                    tempdeposit.ChequeWithOutDate = deposit.ChequeWithOutDate.ChequeWithOutDateViewModelToModel();
                    break;
            }

            return tempdeposit;
        }

        public static Models.Entities.Payment PaymentViewModelToModel(this ViewPaymentViewModel payment)
        {
            return new Models.Entities.Payment
            {
                Amount = payment.Amount,
                Date = payment.Date,
                State = payment.State,
                Type = payment.Type,
                TypeOfPayment = payment.TypeOfPayment,
                Id = payment.Id,
                Notes = payment.Notes,
                ContractId = payment.ContractId
            };
        }

        public static Models.Entities.Contract ContractViewModelToModel(this ViewContractViewModel contract)
        {
            return new Models.Entities.Contract
            {
                ContractAmount = contract.ContractAmount,
                ContractState = contract.ContractState,
                UnitId = contract.UnitId,
                EndDate = contract.EndDate,
                SignAtt = contract.SignAtt,
                Id = contract.Id,
                NoOfPayments = contract.NoOfPayments,
                TypeOfPayment = contract.TypeOfPayment,
                StartDate = contract.StartDate,
                CreateContractDate = contract.CreateDate,
                TenantId = contract.TenantId,
                TawtheeqAtt = contract.TawtheeqAtt,
                TawtheeqNo = contract.TawtheeqNo,
                DepositId = contract.DepositId,
                Deposit = contract.Deposit.DepositViewModelToModel(),
                Notes = contract.Notes,
                HossamFullAuthTaxes = contract.HossamFullAuthTaxes
                
            };
        }

        public static Models.Entities.Project ProjectViewModelToModel(this ViewProjectViewModel project)
        {
            global::HossamFullAuth.Services.Project.ProjectUtilityAccountCodec.TrySerialize(
                project.ElectricityAndWaterAccounts,
                out var utilityAccounts);

            return new Models.Entities.Project
            {
                Name = project.Name,
                Address = project.Address,
                TypeOfProject = project.TypeOfProject,
                PrpNo = project.PRPNo,
                Id = project.Id,
                LandNo = project.LandNo,
                Emirates = project.Emirates,
                ElectricityAndWaterAcoount = utilityAccounts,
                NoofUnits = project.NoofUnits,
                OwnerId = project.OwnerId,
                PlotNo = project.PlotNo,
                UnitsCount = project.UnitsCount,
                BankAccountsId = project.BankAccountId
            };
        }

        public static Models.Entities.Unit UnitViewModelToModel(this ViewUnitViewModel unit)
        {
            return new Models.Entities.Unit
            {
                FloorNo = unit.FloorNo,
                Id = unit.Id,
                Name = unit.Name,
                NumberOfRooms = unit.NumberOfRooms,
                PremiseNo = unit.PremiseNo,
                ProjectId = unit.ProjectId,
                State = unit.State,
                TawtheeqNo = unit.TawtheeqNo,
                TypeOfUnit = unit.TypeOfUnit

            };
        }

        public static Models.Entities.TenantIdentification TenantIdentificationViewModelToModel(
            this ViewTenantIdentificationViewModel tenantIdentification)
        {
            return new Models.Entities.TenantIdentification
            {
                AttachmentDocument = tenantIdentification.AttachmentDocument,
                Identification = tenantIdentification.Identification,
                Number = tenantIdentification.Number,
                Type = tenantIdentification.Type,
            };
        }

        public static Models.Entities.Tenant TenantViewModelToModel(this ViewTenantViewModel tenant)
        {

            return new Models.Entities.Tenant
            {
                Email = tenant.Email,
                FirstName = tenant.FirstName,
                TenantIdentifications = tenant.TenantIdentifications
                    .Select(c => c.TenantIdentificationViewModelToModel()).ToList(),
                Id = tenant.Id,
                LastName = tenant.LastName,
                PhoneNo = tenant.PhoneNo,
                OfficeNumber = tenant.OfficeNumber,
                Type = tenant.Type

            };
        }
    }
}
