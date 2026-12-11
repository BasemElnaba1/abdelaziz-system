using System;
using System.Linq;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.ApplicationLog;
using HossamFullAuth.ViewModels.CaseContract;
using HossamFullAuth.ViewModels.Cash;
using HossamFullAuth.ViewModels.Cheque;
using HossamFullAuth.ViewModels.ChequeWithOutDate;
using HossamFullAuth.ViewModels.CloseContract;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Deposit;
using HossamFullAuth.ViewModels.Installment;
using HossamFullAuth.ViewModels.Investment;
using HossamFullAuth.ViewModels.MultiUnit;
using HossamFullAuth.ViewModels.Owner;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.Refunds;
using HossamFullAuth.ViewModels.TaxPayment;
using HossamFullAuth.ViewModels.TaxSetting;
using HossamFullAuth.ViewModels.Tenant;
using HossamFullAuth.ViewModels.TenantIdentification;
using HossamFullAuth.ViewModels.Termination;
using HossamFullAuth.ViewModels.Transfer;
using HossamFullAuth.ViewModels.Unit;
using HossamFullAuth.ViewModels.UnitHistory;

namespace HossamFullAuth.Services.Core
{
    public static class ModelToViewModel
    {
        public static ViewInvestmentViewModel InvestmentModelToViewModel(this Models.Entities.Investment model)
        {
            return new ViewInvestmentViewModel()
            {
                Amount = model.Amount,
                BankAccountsId = model.BankAccountsId,
                Id = model.Id,
                OwnerId = model.OwnerId,
                Name = model.Name,
                NoOfInstallments = model.NoOfInstallments
            };
        }

        public static ViewMultiUnitViewModel MultiUnitModelToViewModel(this Models.Entities.MultiUnit model)
        {
            return new ViewMultiUnitViewModel()
            {
                ContractId = model.ContractId,
                Id = model.Id,
                UnitId = model.UnitId
            };
        }

        public static ViewInstallmentViewModel InstallmentModelToViewModel(this Models.Entities.Installment model)
        {
            return new ViewInstallmentViewModel()
            {
                Id = model.Id,
                Date = model.Date,
                State = model.State,
                Amount = model.Amount,
                BankAccountsId = model.BankAccountsId,
                CheckAttachment = model.CheckAttachment,
                InvestmentId = model.InvestmentId,
                ReceiptAttachment = model.ReceiptAttachment
            };
        }

        public static ViewTaxSettingViewModel TaxModelToViewModel(
            this Models.Entities.Tax taxSettings)
        {
            return new ViewTaxSettingViewModel()
            {
                Id = taxSettings.Id,
                OwnerId = taxSettings.OwnerId,
                From = taxSettings.From,
                To = taxSettings.To
            };
        }
        public static ViewAccountViewModel BankAccountModelToViewModel(
            this Models.Entities.BankAccounts model)
        {
            return new ViewAccountViewModel()
            {
                Id = model.Id,
                Version = model.Version,
                AccountName = model.AccountName,
                AccountValue = model.AccountValue,
                AccountType = model.AccountType,
                BankName = model.BankName,
                AccountNumberOrIban = model.AccountNumberOrIban,
                Branch = model.Branch
            };
        }

        public static ViewTaxPaymentViewModel TaxPaymentModelToViewModel(
            this Models.Entities.TaxPayment taxesPayments)
        {
            return new ViewTaxPaymentViewModel()
            {
                Id = taxesPayments.Id,
                Amount = taxesPayments.Amount,
                IsPay = taxesPayments.IsPay,
                IsPayDate = taxesPayments.IsPayDate,
                OwnerId = taxesPayments.OwnerId,
                PaymentFormDate = taxesPayments.PaymentFormDate,
                PaymentToDate =taxesPayments.PaymentToDate,
                TaxAtt = taxesPayments.TaxAttachment
            };
        }

        public static ViewProjectViewModel ProjectModelToViewModel(this Models.Entities.Project project)
        {
            var utilityAccounts = global::HossamFullAuth.Services.Project.ProjectUtilityAccountCodec.Deserialize(
                project.ElectricityAndWaterAcoount);

            return new ViewProjectViewModel
            {
                ImagePath = project.ImagePath,
                Name = project.Name,
                Address = project.Address,                
                TypeOfProject = project.TypeOfProject,
                PRPNo = project.PrpNo,
                LandNo = project.LandNo,
                Id = project.Id,
                Emirates = project.Emirates,
                ElectricityAndWaterAcoount = utilityAccounts[0],
                ElectricityAndWaterAccounts = utilityAccounts,
                NoofUnits = project.NoofUnits,
                OwnerId = project.OwnerId,
                PlotNo = project.PlotNo,
                UnitsCount = project.UnitsCount,
               BankAccountId = project.BankAccountsId
            };
        }

        public static ApplicationLogViewModel ApplicationLogModelToViewModel(this Models.ApplicationLog log)
        {
            return new ApplicationLogViewModel()
            {
                Id = log.Id,
                Data = log.Data,
                Description = log.Description,
                Ip = log.Ip,
                Title = log.Title,
                Url = log.Url
            };
        }

        public static ViewUnitHistoryViewModel UnitHistoryModelToViewModel(this Models.Entities.UnitHistory unitHistory)
        {
            return new ViewUnitHistoryViewModel
            {
                Id = unitHistory.Id,
                Date = unitHistory.Date,
                State = unitHistory.State,
                UnitId = unitHistory.UnitId
            };
        }

        public static ViewOwnerViewModel OwnerModelToViewModel(this Models.Entities.Owner owner)
        {
            return new ViewOwnerViewModel
            {
                Id = owner.Id,
                Name = owner.Name,
                PhoneNumber = owner.PhoneNo,
                Address = owner.Address,
                TrnNo = owner.TrnNo,
                OfficeNumber = owner.OfficeNumber,
                ProjectsCount = owner.Projects.Count,

            };
        }

        public static ViewUnitViewModel UnitModelToViewModel(this Models.Entities.Unit unit)
        {
            return new ViewUnitViewModel
            {
                FloorNo = unit.FloorNo,
                Id = unit.Id,
                Name = unit.Name,
                NumberOfRooms = unit.NumberOfRooms,
                PremiseNo = unit.PremiseNo,
                State = unit.State,
                TawtheeqNo = unit.TawtheeqNo,
                TypeOfUnit = unit.TypeOfUnit,
                ProjectId = unit.ProjectId
            };
        }

        public static ViewTerminationViewModel TerminationModelToViewModel(this Models.Entities.Termination termination)
        {
            return new ViewTerminationViewModel()
            {
                Date = termination.Date,
                ContractId = termination.ContractId,
                ADDC = termination.AddcAtt,
                Id = termination.Id,
                Letter = termination.LetterAtt,
                PaymentApproval = termination.PaymentApprovalAtt,
                Tawtheeq = termination.TawtheeqAtt,
                TerminationDetails = termination.TerminationDetails
            };
        }

        public static ViewRefundsViewModel RefundsModelToViewModel(this Models.Entities.Refunds refunds)
        {
            return new ViewRefundsViewModel()
            {
                Date = refunds.Date,
                Id = refunds.Id,
                Amount = refunds.Amount,
                Type = refunds.Type,
                TerminationId = refunds.TerminationId,
                CashId = refunds.CashId,
                ChqeueId = refunds.ChqeueId,
                TransferId = refunds.TransferId
            };
        }

        public static ViewCloseContractViewModel CloseContractModelToViewModel(
            this Models.Entities.CloseContract contract)
        {
            return new ViewCloseContractViewModel()
            {
                ContractId = contract.ContractId,
                ContractClosingForm = contract.ContractClosingFormAtt,
                Date = contract.Date,
                ExpensesBill = contract.ExpensesBillAtt,
                Id = contract.Id,
                WaterAndElectriyBill = contract.WaterAndElectriyBillAtt

            };
        }
        public static ViewCaseContractViewModel CaseContractModelToViewModel(
            this Models.Entities.CaseContract contract)
        {
            return new ViewCaseContractViewModel()
            {
                ContractId = contract.ContractId,
                ContractCasingForm = contract.ContractCasingFormAtt,
                Date = contract.Date,
                Id = contract.Id,

            };
        }
        public static ViewCashViewModel CashModelToViewModel(this Models.Entities.Cash cash)
        {
            return new ViewCashViewModel
            {
                Id = cash.Id,
                Amount = cash.Amount,
                BankState = cash.BankStateAtt,
                DateInsideAccount = cash.DateInsideAccount,
                ReceivedDate = cash.ReceivedDate,
                DepositRec = cash.DepositRecAtt
            };
        }

        public static ViewChequeWithOutDateViewModel ChequeWithOutDateModelToViewModel(
            this Models.Entities.ChequeWithOutDate chequeWithOutDate)
        {
            return new ViewChequeWithOutDateViewModel
            {
                Id = chequeWithOutDate.Id,
                Amount = chequeWithOutDate.Amount
            };
        }

        public static ViewTransferViewModel TransferModelToViewModel(this Models.Entities.Transfer transfer)
        {
            return new ViewTransferViewModel
            {
                Id = transfer.Id,
                Amount = transfer.Amount,
                ReferenceNumber = transfer.ReferenceNumber,
                BankStateAtt = transfer.BankStateAtt,
                TransferApprovalAtt = transfer.TransferApprovalAtt,
                DateOfCollect = transfer.DateOfCollect
            };
        }

        public static ViewChequeViewModel ChequeModelToViewModel(this Models.Entities.Cheque cheque)
        {
            return new ViewChequeViewModel
            {
                Id = cheque.Id,
                Version = cheque.Version,
                Amount = cheque.Amount,
                BankName = cheque.BankName,
                BankStateAtt = cheque.BankStateAtt,
                ReceivedDate = cheque.ReceivedDate,
                DateInsideAccount = cheque.DateInsideAccount,
                ChequeNo = cheque.ChequeNo,
                CopyAtt = cheque.CopyAtt,
                DateOfCollect = cheque.DateOfCollect,
                DateOfCollectAtt = cheque.DateOfCollectAtt,
                ReturnProofAtt = cheque.ReturnProofAtt,
                Status = cheque.Status,
                ReturnedDate = cheque.ReturnedDate,
                ReturnReason = cheque.ReturnReason,
                BounceFee = cheque.BounceFee,
                ReturnNotes = cheque.ReturnNotes,
                DepositAttemptCount = cheque.DepositAttemptCount,
                OriginalChequeId = cheque.OriginalChequeId,
                OriginalChequeNo = cheque.OriginalCheque?.ChequeNo ?? string.Empty,
                BankAccountsId = cheque.BankAccountsId,
                BankAccountName = cheque.BankAccounts?.AccountName ?? string.Empty,
                ChequeBankBatchId = cheque.ChequeBankBatchId,
                BatchNumber = cheque.BankBatch?.BatchNumber ?? string.Empty
            };
        }

        public static ViewDepositViewModel DepositModelToViewModel(this Models.Entities.Deposit deposit)
        {
            var result = new ViewDepositViewModel
            {
                Id = deposit.Id,
                DepositType = deposit.DepositType,
                InsideAccount = deposit.InsideAccount,
                Reforms = deposit.Reforms
            };
            switch (deposit.DepositType)
            {
                case DepositType.Cash:
                    result.CashId = deposit.CashId;
                    result.Cash = deposit.Cash.CashModelToViewModel();
                    break;
                case DepositType.Cheque:
                    result.ChequeId = deposit.ChequeId;
                    result.Cheque = deposit.Cheque.ChequeModelToViewModel();
                    break;
                case DepositType.ChequeWithOutDate:
                    result.ChequeWithOutDateId = deposit.ChequeWithOutDateId;
                    result.ChequeWithOutDate = deposit.ChequeWithOutDate.ChequeWithOutDateModelToViewModel();
                    break;
            }

            return result;
        }

        public static ViewTenantIdentificationViewModel TenantIdentificationModelToViewModel(
            this Models.Entities.TenantIdentification tenantIdentification)
        {
            return new ViewTenantIdentificationViewModel()
            {
                AttachmentDocument = tenantIdentification.AttachmentDocument,
                Identification = tenantIdentification.Identification,
                Number = tenantIdentification.Number,
                TenantId = tenantIdentification.Tenant.Id,
                Type = tenantIdentification.Type
            };
        }

        public static CustomizeInstallmentViewModel CustomizeViewInstallmentViewModel(
            this Models.Entities.Installment model)
        {
            return new CustomizeInstallmentViewModel()
            {
                Date = model.Date,
                State = model.State,
                OwnerId = model.Investment.OwnerId,
                InvestmentId = model.InvestmentId,
                OwnerName = model.Investment.Owner.Name,
                InstallmentAccountName = model.BankAccounts.AccountName,
                InstallmentAmount = model.Amount,
                InstallmentId = model.Id,
                InvestmentAccountName = model.Investment.BankAccounts.AccountName,
                InvestmentName = model.Investment.Name,
                InstallmentBankAccountsId = model.BankAccountsId,
                InvestmentBankAccountsId = model.Investment.BankAccountsId
            };
        }

        public static CustomizeViewPaymentViewModel CustomizeViewPaymentViewModel(this Models.Entities.Payment payment)
        {
            return new CustomizeViewPaymentViewModel()
            {
                CreateDate = payment.Contract.CreateContractDate,
                StartDate = payment.Contract.StartDate,
                EndDate = payment.Contract.EndDate,
                Date = payment.Date,
                ContractId = payment.ContractId,
                PaymnetId = payment.Id,
                Version = payment.Version,
                ContractState = payment.Contract.ContractState,
                NoOfPayments = payment.Contract.NoOfPayments,
                TypeOfPayment = payment.TypeOfPayment,
                Status = "",
                TenantName = payment.Contract.Tenant.FirstName + " " + payment.Contract.Tenant.LastName,
                TawtheeqNo = payment.Contract.TawtheeqNo,
                State = payment.State,
                Amount = payment.Amount,
                DepositType = payment.Contract.Deposit.DepositType,
                OwnerName = payment.Contract.Unit.Project.Owner?.Name ?? "Unassigned",
                ProjectName = payment.Contract.Unit.Project.Name,
                ProjectBankAccountName = payment.Contract.Unit.Project.BankAccounts?.AccountName
                                         ?? string.Empty,
                TenantId = payment.Contract.TenantId,
                UnitId = payment.Contract.UnitId,
                ContractAmount = payment.Contract.ContractAmount,
                InvoiceNo = payment.Contract.InvoiceNo,
                UnitName = payment.Contract.Unit.Name,
                UnitState = payment.Contract.Unit.State.ToString(),
                ProjectId = payment.Contract.Unit.Project.Id,
                Cheque = payment.TypeOfPayment == TypeOfPayment.Cheque
                    ? payment.Chqeue?.ChequeModelToViewModel()
                    : null,
                HasReliableChequeWorkflow = payment.TypeOfPayment == TypeOfPayment.Cheque
                    && payment.Chqeue != null
                    && payment.WorkflowGeneration == PaymentWorkflowGeneration.V2,
                Transfer = payment.TypeOfPayment == TypeOfPayment.BankTransfer
                    ? payment.Transfer?.TransferModelToViewModel()
                    : null,
                Cash = payment.TypeOfPayment == TypeOfPayment.Cash ? payment.Cash?.CashModelToViewModel() : null,
                OwnerId = payment.Contract.Unit.Project.Owner?.Id ?? 0,
                Type = payment.Type,
                DateOfCollect = payment.TypeOfPayment == TypeOfPayment.BankTransfer
                    ? payment.Transfer?.DateOfCollect
                    : (payment.TypeOfPayment == TypeOfPayment.Cheque
                        ? payment.Chqeue?.DateOfCollect
                        : (payment.TypeOfPayment == TypeOfPayment.Cash ? payment.Cash?.DateInsideAccount : null))
            };
        }

        public static ViewPaymentViewModel PaymentModelToViewModel(this Models.Entities.Payment payment)
        {
            return new ViewPaymentViewModel()
            {
                Amount = payment.Amount,
                ContractId = payment.ContractId,
                Date = payment.Date,
                Version = payment.Version,
                ScheduledChequeBankName = payment.ScheduledChequeBankName,
                ScheduledChequeNumber = payment.ScheduledChequeNumber,
                ScheduledTransferReference = payment.ScheduledTransferReference,
                TargetAccountId = payment.TargetAccountId,
                TargetAccountName = payment.TargetAccount?.AccountName,
                ObligationPeriodStart = payment.ObligationPeriodStart,
                ObligationPeriodEnd = payment.ObligationPeriodEnd,
                Id = payment.Id,
                State = payment.State,
                LegalCaseId = payment.LegalCaseId,
                LegalCaseNumber = payment.LegalCase != null
                    ? (string.IsNullOrWhiteSpace(payment.LegalCase.CaseNumber) ? $"Case #{payment.LegalCase.Id}" : payment.LegalCase.CaseNumber)
                    : null,
                VoidedAt = payment.VoidedAt,
                VoidReason = payment.VoidReason,
                Type = payment.Type,
                CashId = payment.CashId,
                ChqeueId = payment.ChqeueId,
                TransferId = payment.TransferId,
                TypeOfPayment = payment.TypeOfPayment,
                Notes=payment.Notes,
                
            };
        }

        public static ViewContractViewModel ContractModelToViewModel(this Models.Entities.Contract contract)
        {
            return new ViewContractViewModel
            {
                ContractAmount = contract.ContractAmount,
                Version = contract.Version,
                ContractState = contract.ContractState,
                EndDate = contract.EndDate,
                Id = contract.Id,
                NoOfPayments = contract.NoOfPayments,
                TypeOfPayment = contract.TypeOfPayment,
                SignAtt = contract.SignAtt,
                StartDate = contract.StartDate,
                CreateDate = contract.CreateContractDate,
                TawtheeqAtt = contract.TawtheeqAtt,
                TawtheeqNo = contract.TawtheeqNo,
                TenantId = contract.TenantId,
                UnitId = contract.UnitId,
                DepositId = contract.DepositId,
                InvoiceNo = contract.InvoiceNo,
                IsSend = contract.IsSend,
                SendDate = contract.SendDate,
                Notes = contract.Notes,
                ActualTerminationDate = contract.ActualTerminationDate,
                TerminationReason = contract.TerminationReason,
                HossamFullAuthTaxes = contract.HossamFullAuthTaxes
            };
        }

        public static CustomizeViewContractViewModel CustomizeContractModelToViewModel(
            this Models.Entities.Contract contract, string status)
        {
            return new CustomizeViewContractViewModel()
            {
                CreateDate = contract.CreateContractDate,
                StartDate = contract.StartDate,
                ContractId = contract.Id,
                ContractState = contract.ContractState,
                DepositType = contract.Deposit.DepositType,
                EndDate = contract.EndDate,
                TenantId = contract.TenantId,
                TypeOfPayment = contract.TypeOfPayment,
                TenantName = contract.Tenant.FirstName + " " + contract.Tenant.LastName,
                NoOfPayments = contract.NoOfPayments,
                TawtheeqNo = contract.TawtheeqNo,
                UnitId = contract.UnitId,
                Status = status,
                UnitName = contract.Unit.Name,
                UnitState = contract.Unit.State.ToString(),
                OwnerName = contract.Unit.Project.Owner?.Name ?? "Unassigned",
                ProjectName = contract.Unit.Project.Name,
                ProjectId = contract.Unit.ProjectId,
                OwnerId = contract.Unit.Project.Owner?.Id ?? 0,
                ContractAmount = contract.ContractAmount,
                InvoiceNo = contract.InvoiceNo,
                TenantEmail = contract.Tenant.Email
            };
        }

        public static ViewTenantViewModel TenantModelToViewModel(this Models.Entities.Tenant tenant)
        {
            var result = new ViewTenantViewModel();
            switch (tenant.Type)
            {
                //HossamFullAuth
                case Models.Enums.Type.HossamFullAuth:
                    result = new ViewTenantViewModel
                    {
                        Email = tenant.Email,
                        FirstName = tenant.FirstName,
                        Id = tenant.Id,
                        LastName = tenant.LastName,
                        PhoneNo = tenant.PhoneNo,
                        OfficeNumber = tenant.OfficeNumber,
                        Type = tenant.Type,
                        // ReSharper disable once PossibleNullReferenceException
                        LicinseNo = tenant.TenantIdentifications.FirstOrDefault(c =>
                            c.Identification == Identification.LicinseNo && c.TenantId == tenant.Id &&
                            c.Type == tenant.Type)?.Number ?? string.Empty,
                        // ReSharper disable once PossibleNullReferenceException
                        TrnNo = tenant.TenantIdentifications.FirstOrDefault(c =>
                            c.Identification == Identification.TrnNo && c.TenantId == tenant.Id &&
                            c.Type == tenant.Type)?.Number ?? string.Empty,
                        TenantIdentifications = tenant.TenantIdentifications
                            .Select(t => t.TenantIdentificationModelToViewModel()).ToList(),
                        ContractCount = tenant.Contracts.Count(c =>
                            !c.IsDeleted && c.EndDate >= DateTime.Today &&
                            c.ContractState == ContractState.New)
                    };
                    break;
                //person
                case Models.Enums.Type.Person:
                    result = new ViewTenantViewModel
                    {
                        Email = tenant.Email,
                        FirstName = tenant.FirstName,
                        Id = tenant.Id,
                        // ReSharper disable once PossibleNullReferenceException
                        IdNo = tenant.TenantIdentifications.FirstOrDefault(c =>
                            c.Identification == Identification.IdNo && c.TenantId == tenant.Id &&
                            c.Type == tenant.Type)?.Number ?? string.Empty,
                        // ReSharper disable once PossibleNullReferenceException
                        PassportNo = tenant.TenantIdentifications.FirstOrDefault(c =>
                            c.Identification == Identification.PassportNo && c.TenantId == tenant.Id &&
                            c.Type == tenant.Type)?.Number ?? string.Empty,
                        LastName = tenant.LastName,
                        PhoneNo = tenant.PhoneNo,
                        OfficeNumber = tenant.OfficeNumber,
                        Type = tenant.Type,
                        TenantIdentifications = tenant.TenantIdentifications
                            .Select(t => t.TenantIdentificationModelToViewModel()).ToList(),
                        ContractCount = tenant.Contracts.Count(c =>
                            !c.IsDeleted && c.EndDate >= DateTime.Today &&
                            c.ContractState == ContractState.New)
                    };
                    break;
            }

            return result;
        }
    }
}
