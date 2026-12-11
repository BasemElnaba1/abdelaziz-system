using System;
using System.Data;
using Microsoft.EntityFrameworkCore.Storage;
using HossamFullAuth.Repositories.ApplicationLog.Interfaces;
using HossamFullAuth.Repositories.SupplierServices;
using HossamFullAuth.Repositories.BankAccounts.Interfaces;
using HossamFullAuth.Repositories.BankAccountTransactions.Interfaces;
using HossamFullAuth.Repositories.BankTransfer.Interfaces;
using HossamFullAuth.Repositories.CaseContract.Interfaces;
using HossamFullAuth.Repositories.Cash.Interfaces;
using HossamFullAuth.Repositories.Cheque.Interfaces;
using HossamFullAuth.Repositories.ChequeBankBatch.Interfaces;
using HossamFullAuth.Repositories.ChequeSettlement.Interfaces;
using HossamFullAuth.Repositories.ChequeSettlementJournal.Interfaces;
using HossamFullAuth.Repositories.ChequeWithOutDate.Interfaces;
using HossamFullAuth.Repositories.CloseContract.Interfaces;
using HossamFullAuth.Repositories.Contract.Interfaces;
using HossamFullAuth.Repositories.Deposit.Interfaces;
using HossamFullAuth.Repositories.EmailContractHistory.Interfaces;
using HossamFullAuth.Repositories.Employee.Interfaces;
using HossamFullAuth.Repositories.Expenses.Interfaces;
using HossamFullAuth.Repositories.Installment.Interfaces;
using HossamFullAuth.Repositories.Investment.Interfaces;
using HossamFullAuth.Repositories.MultiUnit.Interfaces;
using HossamFullAuth.Repositories.Owner.Interfaces;
using HossamFullAuth.Repositories.Payment.Interfaces;
using HossamFullAuth.Repositories.Project.Interfaces;
using HossamFullAuth.Repositories.Request.Interfaces;
using HossamFullAuth.Repositories.Salary.Interfaces;
using HossamFullAuth.Repositories.SalaryBounce.Interface;
using HossamFullAuth.Repositories.Supplier.Interfaces;
using HossamFullAuth.Repositories.SupplierContract.Interfaces;
using HossamFullAuth.Repositories.TaxPayment.Interfaces;
using HossamFullAuth.Repositories.TaxSetting.Interfaces;
using HossamFullAuth.Repositories.Tenant.Interfaces;
using HossamFullAuth.Repositories.Termination.Interfaces;
using HossamFullAuth.Repositories.TypeOfService.Interfaces;
using HossamFullAuth.Repositories.Unit.Interfaces;
using HossamFullAuth.Repositories.UnitHistory.Interfaces;

namespace HossamFullAuth.Repositories.Interfaces
{
using BankAccounts = HossamFullAuth.Models.Entities.BankAccounts;
using CaseContract = HossamFullAuth.Models.Entities.CaseContract;
using Cash = HossamFullAuth.Models.Entities.Cash;
using Cheque = HossamFullAuth.Models.Entities.Cheque;
using ChequeWithOutDate = HossamFullAuth.Models.Entities.ChequeWithOutDate;
using CloseContract = HossamFullAuth.Models.Entities.CloseContract;
using Contract = HossamFullAuth.Models.Entities.Contract;
using Deposit = HossamFullAuth.Models.Entities.Deposit;
using EmailContractHistory = HossamFullAuth.Models.Entities.EmailContractHistory;
using Employee = HossamFullAuth.Models.Entities.Employee;
using Expenses = HossamFullAuth.Models.Entities.Expenses;
using Installment = HossamFullAuth.Models.Entities.Installment;
using Investment = HossamFullAuth.Models.Entities.Investment;
using MultiUnit = HossamFullAuth.Models.Entities.MultiUnit;
using Owner = HossamFullAuth.Models.Entities.Owner;
using Payment = HossamFullAuth.Models.Entities.Payment;
using Project = HossamFullAuth.Models.Entities.Project;
using Request = HossamFullAuth.Models.Entities.Request;
using Supplier = HossamFullAuth.Models.Entities.Supplier;
using SupplierContract = HossamFullAuth.Models.Entities.SupplierContract;
using SupplierServices = HossamFullAuth.Models.Entities.SupplierServices;
using TaxPayment = HossamFullAuth.Models.Entities.TaxPayment;
using Tenant = HossamFullAuth.Models.Entities.Tenant;
using Termination = HossamFullAuth.Models.Entities.Termination;
using TypeOfService = HossamFullAuth.Models.Entities.TypeOfService;
using Unit = HossamFullAuth.Models.Entities.Unit;
using UnitHistory = HossamFullAuth.Models.Entities.UnitHistory;
    public interface IUnitOfWork : IDisposable
    {
        IUnitRepository UnitRepository { get; }
        IUnitHistoryRepository UnitHistoryRepository { get; }
        IContractRepository ContractRepository { get; }
        IDepositRepository DepositRepository { get; }
        IPaymentRepository PaymentRepository { get; }
        IProjectRepository ProjectRepository { get; }
        ICashRepository CashRepository { get; }
        ITenantRepository TenantRepository { get; }
        IOwnerRepository OwnerRepository { get; }
        ISupplierRepository SupplierRepository { get; }
        ITerminationRepository TerminationRepository { get; }
        ICloseContractRepository CloseContractRepository { get; }
        IChequeRepository ChequeRepository { get; }
        IChequeBankBatchRepository ChequeBankBatchRepository { get; }
        IChequeSettlementRepository ChequeSettlementRepository { get; }
        IChequeSettlementJournalRepository ChequeSettlementJournalRepository { get; }
        IBankTransferRepository BankTransferRepository { get; }
        ITypeOfServiceRepository TypeOfService { get; }
        ISupplierContractRepository SupplierContractRepository { get; }
        IExpensesRepository ExpensesRepository { get; }
        IRequestRepository RequestRepository { get; }
        ITaxSettingRepository TaxSettingsRepository { get; }
        ITaxPaymentRepository TaxesPaymentsRepository { get; }
        IChequeWithOutDateRepository ChequeWithOutDateRepository { get; }

        IEmployeeRepository EmployeeRepository { get; }
        IBounceRepository BounceRepository { get; }

        ISalaryRepository SalaryRepository { get; }
        IBankAccountRepository BankAccountRepository { get; }
        IBankAccountTransactionRepository BankAccountTransactionRepository { get; }
        IInvestmentRepository InvestmentRepository { get; }
        IInstallmentRepository InstallmentRepository { get; }
        IMultiUnitRepository MultiUnitRepository { get; }
        ISupplierServiceRepository SupplierServiceRepository { get; }
        IEmailContractHistoryRepository EmailContractHistoryRepository { get; }
        ICaseContractRepository CaseContractRepository { get; }

        IApplicationLogRepository ApplicationLogRepository { get; }
        Microsoft.EntityFrameworkCore.DbContext Context { get; }

        int CommitChanges();
        Task<IDbContextTransaction> BeginTransactionAsync(IsolationLevel isolationLevel);
        IDbContextTransaction BeginTransaction(IsolationLevel isolationLevel);
    }
}
