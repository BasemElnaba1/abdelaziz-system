using HossamFullAuth.Data;
using HossamFullAuth.Repositories.ApplicationLog.Interfaces;
using HossamFullAuth.Repositories.EmailContractHistory.Repository;
using HossamFullAuth.Repositories.SupplierServices;
using HossamFullAuth.Repositories.Interfaces;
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
using Microsoft.EntityFrameworkCore;
using System.Data;
using Microsoft.EntityFrameworkCore.Storage;

namespace HossamFullAuth.Repositories
{
    public class UnitOfWork : IUnitOfWork
    {
        private readonly DbContext _context;

        public UnitOfWork(DbContext context)
        {
            _context = context;
            ProjectRepository = new Project.Repository.ProjectRepository(_context);
            UnitRepository = new Unit.Repository.UnitRepository(_context);
            ContractRepository = new Contract.Repository.ContractRepository(_context);
            TenantRepository = new Tenant.Repository.TenantRepository(_context);
            OwnerRepository = new Owner.Repository.OwnerRepository(_context);
            SupplierRepository = new Supplier.Repository.SupplierRepository(_context);
            DepositRepository = new Deposit.Repository.DepositRepository(_context);
            PaymentRepository = new Payment.Repository.PaymentRepository(_context);
            CashRepository = new Cash.Repository.CashRepository(_context);
            ChequeWithOutDateRepository =
                new ChequeWithOutDate.Repository.ChequeWithOutDateRepository(_context);
            BankTransferRepository = new BankTransfer.Repository.BankTransferRepository(_context);
            ChequeRepository = new Cheque.Repository.ChequeRepository(_context);
            ChequeBankBatchRepository = new ChequeBankBatch.Repository.ChequeBankBatchRepository(_context);
            ChequeSettlementRepository = new ChequeSettlement.Repository.ChequeSettlementRepository(_context);
            ChequeSettlementJournalRepository =
                new ChequeSettlementJournal.Repository.ChequeSettlementJournalRepository(_context);
            TypeOfService = new TypeOfService.Repository.TypeOfServiceRepository(_context);
            SupplierContractRepository = new SupplierContract.Repository.SupplierContractRepository(_context);
            ExpensesRepository = new Expenses.Repository.ExpensesRepository(_context);
            RequestRepository = new Request.Repository.RequestRepository(_context);
            TerminationRepository = new Termination.Repository.TerminationRepository(_context);
            CloseContractRepository = new CloseContract.Repository.CloseContractRepository(_context);
            UnitHistoryRepository = new UnitHistory.Repository.UnitHistoryRepository(_context);
            EmployeeRepository = new Employee.Repository.EmployeeRepository(_context);
            BounceRepository = new SalaryBounce.Repository.BounceRepository(_context);
            SalaryRepository = new Salary.Repository.SalaryRepository(_context);
            TaxSettingsRepository = new TaxSetting.Repository.TaxSettingsRepository(_context);
            TaxesPaymentsRepository = new TaxPayment.Repository.TaxPaymentRepository(_context);
            BankAccountRepository = new BankAccounts.Repository.BankAccountRepository(_context);
            BankAccountTransactionRepository =
                new BankAccountTransactions.Repository.BankAccountTransactionRepository(_context);
            InvestmentRepository = new Investment.Repository.InvestmentRepository(_context);
            InstallmentRepository = new Installment.Repository.InstallmentRepository(_context);
            MultiUnitRepository = new MultiUnit.Repository.MultiUnitRepository(_context);
            SupplierServiceRepository = new SupplierServiceRepository(_context);
            EmailContractHistoryRepository = new EmailContractHistoryRepository(_context);
            CaseContractRepository = new CaseContract.Repository.CaseContractRepository(_context);
            ApplicationLogRepository = new ApplicationLog.Repository.ApplicationLogRepository(_context);
        }

        public ICaseContractRepository CaseContractRepository { get; private set; }
        public IApplicationLogRepository ApplicationLogRepository { get; private set; }
        public IProjectRepository ProjectRepository { get; private set; }
        public IUnitRepository UnitRepository { get; private set; }
        public IUnitHistoryRepository UnitHistoryRepository { get; private set; }
        public IContractRepository ContractRepository { get; private set; }
        public ITenantRepository TenantRepository { get; private set; }
        public IOwnerRepository OwnerRepository { get; private set; }
        public ISupplierRepository SupplierRepository { get; private set; }
        public IBankTransferRepository BankTransferRepository { get; private set; }
        public ITypeOfServiceRepository TypeOfService { get; private set; }
        public ISupplierContractRepository SupplierContractRepository { get; private set; }
        public IRequestRepository RequestRepository { get; private set; }
        public ITaxSettingRepository TaxSettingsRepository { get; private set; }
        public ITaxPaymentRepository TaxesPaymentsRepository { get; private set; }
        public IExpensesRepository ExpensesRepository { get; private set; }
        public IDepositRepository DepositRepository { get; private set; }
        public IPaymentRepository PaymentRepository { get; private set; }
        public ICashRepository CashRepository { get; private set; }
        public IChequeRepository ChequeRepository { get; private set; }
        public IChequeBankBatchRepository ChequeBankBatchRepository { get; private set; }
        public IChequeSettlementRepository ChequeSettlementRepository { get; private set; }
        public IChequeSettlementJournalRepository ChequeSettlementJournalRepository { get; private set; }
        public IChequeWithOutDateRepository ChequeWithOutDateRepository { get; private set; }
        public ITerminationRepository TerminationRepository { get; private set; }
        public ICloseContractRepository CloseContractRepository { get; private set; }
        public IEmployeeRepository EmployeeRepository { get; private set; }

        public IBounceRepository BounceRepository { get; private set; }

        public ISalaryRepository SalaryRepository { get; private set; }

        public IBankAccountRepository BankAccountRepository { get; private set; }
        public IBankAccountTransactionRepository BankAccountTransactionRepository { get; private set; }
        public IInvestmentRepository InvestmentRepository { get; private set; }
        public IInstallmentRepository InstallmentRepository { get; private set; }
        public IMultiUnitRepository MultiUnitRepository { get; private set; }

        public ISupplierServiceRepository SupplierServiceRepository { get; private set; }
        public IEmailContractHistoryRepository EmailContractHistoryRepository { get; private set; }
        public DbContext Context => _context;

        public int CommitChanges()
        {
            return _context.SaveChanges();
        }

        public Task<IDbContextTransaction> BeginTransactionAsync(IsolationLevel isolationLevel) =>
            _context.Database.BeginTransactionAsync(isolationLevel);

        public IDbContextTransaction BeginTransaction(IsolationLevel isolationLevel) =>
            _context.Database.BeginTransaction(isolationLevel);

        public void Dispose()
        {
            _context.Dispose();
        }
    }
}
