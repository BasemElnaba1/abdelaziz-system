using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.Models.Entities;
using System.Data;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Accounts
{
    public class BankAccountServiceManager : IBankAccountServiceManager
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUser _currentUser;
        private readonly IBankAccountSelectionService _selectionService;
        private readonly AppDbContext _context;
        private readonly HossamFullAuth.Services.Pagination.ListPagination? _pagination;

        public BankAccountServiceManager(
            IUnitOfWork unitOfWork,
            ICurrentUser currentUser,
            IBankAccountSelectionService selectionService,
            AppDbContext context, HossamFullAuth.Services.Pagination.ListPagination? pagination = null)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _selectionService = selectionService;
            _context = context;
            _pagination = pagination;
        }

        public List<ViewAccountViewModel> GetAllAccounts()
        {
            return _context.BankAccounts.AsNoTracking()
                .Where(a => !a.IsDeleted)
                .OrderBy(a => a.AccountType)
                .ThenBy(a => a.AccountName)
                .Select(item => new ViewAccountViewModel
                {
                    Id = item.Id,
                    Version = item.Version,
                    AccountName = item.AccountName,
                    AccountValue = item.AccountValue,
                    AccountType = item.AccountType,
                    BankName = item.BankName,
                    AccountNumberOrIban = item.AccountNumberOrIban,
                    Branch = item.Branch
                })
                .ToList();
        }

        public BankAccountStaffIndexViewModel GetIndexPage()
        {
            return new BankAccountStaffIndexViewModel(GetPagedAccounts());
        }

        public BankAccountIndexViewModel GetAccountsPage()
        {
            return new BankAccountIndexViewModel(GetPagedAccounts());
        }

        private List<ViewAccountViewModel> GetPagedAccounts()
        {
            var query = _context.BankAccounts.AsNoTracking().Where(a => !a.IsDeleted);
            var q = _pagination?.Value("q").ToLower() ?? "";
            if (q != "") query = query.Where(a => a.AccountName.ToLower().Contains(q));
            if (_pagination != null) query = _pagination.Apply(query.OrderBy(a => a.AccountName).ThenBy(a => a.Id));
            return query.OrderBy(a => a.AccountType).ThenBy(a => a.AccountName).ThenBy(a => a.Id).Select(a => new ViewAccountViewModel
            {
                Id = a.Id,
                AccountName = a.AccountName,
                AccountValue = a.AccountValue,
                AccountType = a.AccountType,
                BankName = a.BankName,
                AccountNumberOrIban = a.AccountNumberOrIban,
                Branch = a.Branch
            }).ToList();
        }

        public CreateBankAccountViewModel BuildCreateViewModel()
        {
            return new CreateBankAccountViewModel();
        }

        public CreateBankAccountViewModel? BuildCreateViewModelForProject(int projectId)
        {
            var project = _context.Projects.AsNoTracking()
                .Where(item => item.Id == projectId && !item.IsDeleted)
                .Select(item => new
                {
                    item.Id,
                    item.Name
                })
                .SingleOrDefault();
            if (project == null) return null;

            var model = new CreateBankAccountViewModel();
            model.ProjectId = project.Id;
            model.ProjectName = project.Name;
            return model;
        }

        public bool Create(CreateBankAccountViewModel viewModel)
        {
            var accountName = viewModel.AccountName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(accountName)
                || viewModel.AccountValue < 0
                || _unitOfWork.BankAccountRepository.IsNameExist(accountName))
            {
                return false;
            }

            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(_currentUser.UserId))
            {
                return false;
            }

            var account = viewModel.BankAccountViewModelToModel();
            account.Id = 0;
            account.AccountName = accountName;
            account.CreatedByUser = _currentUser.UserId;
            account.UpdatedByUser = _currentUser.UserId;
            using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                _unitOfWork.BankAccountRepository.Add(account);
                var activated = DateTime.UtcNow;
                _unitOfWork.BankAccountTransactionRepository.AddBaseline(
                    new BankAccountLedgerBaseline
                    {
                        BankAccount = account,
                        OpeningBalance = 0m,
                        ActivatedDate = activated,
                        CreatedByUser = _currentUser.UserId,
                        UpdatedByUser = _currentUser.UserId
                    });
                if (account.AccountValue > 0)
                {
                    _unitOfWork.BankAccountTransactionRepository.Add(
                        new BankAccountTransaction
                        {
                            BankAccount = account,
                            TransactionType = BankAccountTransactionType.OpeningBalance,
                            Direction = BankAccountTransactionDirection.Credit,
                            Amount = account.AccountValue,
                            BalanceBefore = 0m,
                            BalanceAfter = account.AccountValue,
                            TransactionDate = account.CreateDate,
                            Description = "Bank Account opening balance",
                            CreatedByUser = _currentUser.UserId,
                            UpdatedByUser = _currentUser.UserId
                        });
                }

                _unitOfWork.CommitChanges();
                transaction.Commit();
                viewModel.Id = account.Id;
                return true;
            }
            catch
            {
                transaction.Rollback();
                return false;
            }
        }

        public ViewAccountViewModel? Get(int id)
        {
            return _context.BankAccounts.AsNoTracking()
                .Where(account => account.Id == id
                                  && !account.IsDeleted)
                .Select(account => new ViewAccountViewModel
                {
                    Id = account.Id,
                    Version = account.Version,
                    AccountName = account.AccountName,
                    AccountValue = account.AccountValue,
                    AccountType = account.AccountType,
                    BankName = account.BankName,
                    AccountNumberOrIban = account.AccountNumberOrIban,
                    Branch = account.Branch
                })
                .SingleOrDefault();
        }

        public EditBankAccountViewModel? BuildEditViewModel(int id)
        {
            var account = Get(id);
            return account == null
                ? null
                : new EditBankAccountViewModel
                {
                    Id = account.Id,
                    Version = account.Version,
                    AccountName = account.AccountName,
                    AccountValue = account.AccountValue,
                    AccountType = account.AccountType,
                    BankName = account.BankName,
                    AccountNumberOrIban = account.AccountNumberOrIban,
                    Branch = account.Branch
                };
        }

        public EditBankAccountViewModel? BuildEditViewModelForProject(int id, int projectId)
        {
            if (!IsLinkedToProject(id, projectId)) return null;
            var model = BuildEditViewModel(id);
            if (model == null) return null;
            var project = _unitOfWork.ProjectRepository.Get(projectId);
            if (project == null) return null;
            model.ProjectId = projectId;
            model.ProjectName = project.Name;
            return model;
        }

        public bool IsLinkedToProject(int accountId, int projectId) =>
            _context.Projects.AsNoTracking().Any(project =>
                project.Id == projectId && !project.IsDeleted && project.BankAccountsId == accountId)
            || _context.PropertyBankAccounts.AsNoTracking().Any(link =>
                link.ProjectId == projectId && link.BankAccountId == accountId && !link.IsDeleted);

        public BankAccountDetailsViewModel? GetDetails(int id)
        {
            var account = _context.BankAccounts.AsNoTracking()
                .Where(item => item.Id == id && !item.IsDeleted)
                .Select(item => new ViewAccountViewModel
                {
                    Id = item.Id,
                    Version = item.Version,
                    AccountName = item.AccountName,
                    AccountValue = item.AccountValue,
                    AccountType = item.AccountType,
                    BankName = item.BankName,
                    AccountNumberOrIban = item.AccountNumberOrIban,
                    Branch = item.Branch
                })
                .SingleOrDefault();
            if (account == null) return null;

            var activity = new List<BankAccountActivityViewModel>();
            activity.AddRange(_context.Expenses.AsNoTracking()
                .Where(expense => !expense.IsDeleted && expense.BankAccountsId == id)
                .Select(expense => new BankAccountActivityViewModel(
                    expense.Id,
                    BankAccountActivityKind.Expense,
                    expense.Date,
                    expense.SupplierContractId.HasValue
                        ? "SC-" + expense.SupplierContractId.Value
                        : expense.Request.UniqueColm,
                    expense.Description,
                    expense.Amount,
                    expense.IsDone,
                    expense.IsDone ? "Paid" : "Pending",
                    "Expenses",
                    "Details"))
                .ToList());
            activity.AddRange(_context.Installments.AsNoTracking()
                .Where(installment => !installment.IsDeleted && installment.BankAccountsId == id)
                .Select(installment => new BankAccountActivityViewModel(
                    installment.Id,
                    BankAccountActivityKind.InvestmentInstallment,
                    installment.Date,
                    "Installment #" + installment.Id,
                    installment.Investment.Name,
                    installment.Amount,
                    installment.State == InstallmentState.Clear,
                    installment.State == InstallmentState.Clear ? "Paid" : "Pending",
                    null,
                    null))
                .ToList());
            activity.AddRange(_context.Salaries.AsNoTracking()
                .Where(salary => !salary.IsDeleted && salary.BankAccountsId == id)
                .Select(salary => new BankAccountActivityViewModel(
                    salary.Id,
                    BankAccountActivityKind.Salary,
                    salary.Date,
                    "Salary #" + salary.Id,
                    salary.Employee.Name,
                    salary.Ammount,
                    salary.State == "Clear",
                    salary.State == "Clear" ? "Paid" : "Pending",
                    null,
                    null))
                .ToList());

            var properties = _context.Projects.AsNoTracking()
                .Where(project => !project.IsDeleted && project.BankAccountsId == id)
                .OrderBy(project => project.Name)
                .Select(project => new BankAccountRelatedItemViewModel(
                    project.Id,
                    project.Name,
                    "Property #" + project.Id,
                    "Project",
                    "Get"))
                .ToList();
            var investments = _context.Investments.AsNoTracking()
                .Where(investment => !investment.IsDeleted && investment.BankAccountsId == id)
                .OrderBy(investment => investment.Name)
                .Select(investment => new BankAccountRelatedItemViewModel(
                    investment.Id,
                    investment.Name,
                    "Investment #" + investment.Id,
                    null,
                    null))
                .ToList();

            return new BankAccountDetailsViewModel(
                account,
                activity.OrderByDescending(item => item.Date).ThenByDescending(item => item.Id).ToList(),
                properties,
                investments);
        }

        public BankAccountEditResult Edit(EditBankAccountViewModel viewModel)
        {
            var currentBankAccount = _unitOfWork.BankAccountRepository.Get(viewModel.Id);
            if (currentBankAccount == null)
                return new BankAccountEditResult(BankAccountEditStatus.NotFound);

            var accountName = viewModel.AccountName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(accountName)
                || _unitOfWork.BankAccountRepository.IsNameExist(accountName, viewModel.Id))
            {
                return new BankAccountEditResult(
                    BankAccountEditStatus.ValidationFailed,
                    "Enter a unique account name.");
            }
            if (viewModel.Version == Guid.Empty)
            {
                return new BankAccountEditResult(
                    BankAccountEditStatus.ValidationFailed,
                    "Reload the account before saving changes.");
            }

            _unitOfWork.BankAccountRepository.SetOriginalVersion(currentBankAccount, viewModel.Version);
            currentBankAccount.AccountName = accountName;
            // AccountValue is a live balance. Only financial workflows may mutate it.
            _unitOfWork.BankAccountRepository.Edit(currentBankAccount);
            try
            {
                _unitOfWork.CommitChanges();
                return new BankAccountEditResult(BankAccountEditStatus.Succeeded);
            }
            catch (DbUpdateConcurrencyException)
            {
                return new BankAccountEditResult(
                    BankAccountEditStatus.ConcurrencyConflict,
                    "This bank account changed while you were editing it. Reload and try again.");
            }
        }

        public List<ViewAccountViewModel> GetAllAccountsWithSelectedProject(int projectId)
        {
            var accounts = _selectionService.GetForProject(projectId)
                .Select(account => new ViewAccountViewModel
                {
                    Id = account.Id,
                    AccountName = account.AccountName,
                    AccountValue = account.CurrentBalance
                })
                .ToList();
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
