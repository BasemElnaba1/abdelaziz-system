using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using HossamFullAuth.Data;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.SupplierContractViewModel;
using HossamFullAuth.ViewModels.Supplier;
using HossamFullAuth.Services.Core;

namespace HossamFullAuth.Services.Expenses
{
    public class ExpensesManagerServices : IExpensesManagerServices
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IExpenseScheduleService _expenseScheduleService;
        public ExpensesManagerServices(
            IUnitOfWork unitOfWork,
            IExpenseScheduleService expenseScheduleService)
        {
            _unitOfWork = unitOfWork;
            _expenseScheduleService = expenseScheduleService;
        }

        public bool CreateExpensesForContract(int? supplierContractId)
            => _expenseScheduleService.CreateForSupplierContract(supplierContractId);

        public bool CreateExpensesForRequest(int? requestId)
            => _expenseScheduleService.CreateForRequest(requestId);

        public ViewExpensesViewModel get(int id)
        {
            var dbExpenses = _unitOfWork.ExpensesRepository.Get(id);

            return new ViewExpensesViewModel
            {
                Amount = dbExpenses.Amount,
                ApprovalAtt = dbExpenses.ApprovalAtt,
                Date = dbExpenses.Date,
                Description = dbExpenses.Description,
                Id = dbExpenses.Id,
                IsDone = dbExpenses.IsDone,
                ReceiptAtt = dbExpenses.ReceiptAtt,
                Version = dbExpenses.Version,
            };
        }

        public List<ViewExpensesViewModel> GetExpensesForContract(int? id)
        {
            var dbExpenses = _unitOfWork.ExpensesRepository.GetExpensesForContract(id);
            var vmExpenses = new List<ViewExpensesViewModel>();
            foreach (var item in dbExpenses)
            {
                vmExpenses.Add(new ViewExpensesViewModel
                {
                    Id = item.Id,
                    Amount = item.Amount,
                    Date = item.Date,
                    ApprovalAtt = item.ApprovalAtt,
                    ReceiptAtt = item.ReceiptAtt,
                    SupplierContract = new ViewModels.SupplierContractViewModel.ViewSupplierContractViewModel { SupplierContractId = item.SupplierContractId, NOOfPayment = item.SupplierContract.NOOfPayment, SupplierId = item.SupplierContract.SupplierId },
                    IsDone = item.IsDone,
                    Description = item.Description

                });
            }

            return vmExpenses;
        }

        public List<ViewExpensesViewModel> GetExpensesForRequest(int? id)
        {
            var dbExpenses = _unitOfWork.ExpensesRepository.GetExpensesForRequest(id);
            var vmExpenses = new List<ViewExpensesViewModel>();
            foreach (var item in dbExpenses)
            {
                vmExpenses.Add(new ViewExpensesViewModel
                {
                    Id = item.Id,
                    Amount = item.Amount,
                    Date = item.Date,
                    Request = new ViewModels.Request.ViewRequestViewModel
                    {
                        Id = item.Request.Id,
                        NOOfPayment = item.Request.NOOfPayment,
                        SupplierId = item.Request.SupplierId ?? 0
                    },
                    ApprovalAtt = item.ApprovalAtt,
                    ReceiptAtt = item.ReceiptAtt,
                    IsDone = item.IsDone,
                    Description = item.Description

                });
            }

            return vmExpenses;
        }

        public ExpenseLinesViewModel GetExpenseLines(int? id, string type)
        {
            if (!TryParseSource(type, out var sourceType))
                throw new ArgumentException("The expense source type is invalid.", nameof(type));
            var expenses = sourceType == ExpenseSourceType.SupplierContract
                ? GetExpensesForContract(id)
                : GetExpensesForRequest(id);
            var accounts = _unitOfWork.BankAccountRepository.GetAllNotDeleted()
                .Select(account => account.BankAccountModelToViewModel()).ToList();
            return new ExpenseLinesViewModel(expenses, accounts);
        }

        public ExpenseLookupOptions GetReportLookupOptions()
        {
            return new ExpenseLookupOptions(
                _unitOfWork.BankAccountRepository.GetAllNotDeleted()
                    .Select(account => account.BankAccountModelToViewModel()).ToList(),
                _unitOfWork.ProjectRepository.GetAllNotDeleted()
                    .Select(project => project.ProjectModelToViewModel()).ToList(),
                _unitOfWork.SupplierRepository.GetAllNotDeleted()
                    .Select(supplier => new ViewSupplierViewModel
                    {
                        Id = supplier.Id,
                        Name = supplier.Name
                    }).ToList());
        }

        public ExpenseScheduleOperationResult ChangePaymentCount(
            int? id,
            ExpenseSourceType sourceType,
            int numberOfPayments) =>
            _expenseScheduleService.ChangePaymentCount(id, sourceType, numberOfPayments);

        public List<ViewExpensesReportViewModel> RBySupplier(CreateExpensesReportViewModel model)
        {
            string supplierName = "";
            string projectName = "_";
            string unitName = "_";
            string supplierContractDetails = "_";
            string RequestDetails = "_";
            string employee = "_";
            string state;
            string AccountName = "_";

            List<ViewExpensesReportViewModel> vmExpenses = new List<ViewExpensesReportViewModel>();


            var dbExpenses = _unitOfWork.ExpensesRepository.RBySupplier(model);
            var t2 = dbExpenses.Sum(n => n.Amount);
            foreach (var item in dbExpenses)
            {
                if (item.SupplierContract != null)
                {
                    supplierName = item.SupplierContract.Supplier.Name;
                    supplierContractDetails = "DETAILS";
                    RequestDetails = "_";
                    projectName = item.SupplierContract.Project.Name;
                }
                else if (item.Request != null)
                {
                    supplierName = item.Request.Supplier.Name;
                    projectName = item.Request.Project.Name;
                    RequestDetails = "DETAILS";
                    supplierContractDetails = "_";

                    if (item.Request.Unit != null)
                    {
                        unitName = item.Request.Unit.Name;
                    }
                }

                if (item.IsDone)
                {
                    state = "Clear";
                }
                else
                {
                    state = "Pending";
                }

                if (item.BankAccounts != null)
                {
                    AccountName = item.BankAccounts.AccountName;
                }
                vmExpenses.Add(new ViewExpensesReportViewModel
                {
                    Amount = item.Amount,
                    Date = item.Date,
                    Id = item.Id,
                    State = state,
                    SupplierName = supplierName,
                    RequestId = item.RequestId,
                    SupplierContractId = item.SupplierContractId,
                    ProjectName = projectName,
                    UnitName = unitName,
                    RequestDetails = RequestDetails,
                    SupplierContractDetails = supplierContractDetails,
                    AccountName = AccountName,
                    Employee = employee
                });
            }
            if (model.ProjectId == 0 && model.SupplierId == 0 && model.UnitId == 0)
            {
                var dbSalaries = _unitOfWork.SalaryRepository.RByDate(model);
                foreach (var item in dbSalaries)
                {
                    vmExpenses.Add(new ViewExpensesReportViewModel
                    {
                        AccountName = item.BankAccounts.AccountName,
                        Employee = item.Employee.Name,
                        State = item.State,
                        Amount = item.Ammount,
                        Date = item.Date,
                        SupplierName = "_",
                        RequestDetails = "_",
                        SupplierContractDetails = "_",
                        ProjectName = "_",
                        UnitName = "_",
                    });
                }
            }

            if (model.ProjectId > 0 && model.SupplierId == 0 && model.UnitId == 0)
            {
                var salaries = GetSalaryExpForProject(new CreateProjectExpensesReportViewModel { FromDate = model.FromDate, ProjectId = model.ProjectId, ToDate = model.ToDate });


                foreach (var item in salaries)
                {
                    vmExpenses.Add(new ViewExpensesReportViewModel
                    {
                        AccountName = item.AccountName,
                        Employee = item.Employee,
                        State = item.State,
                        Amount = item.Amount,
                        Date = item.Date,
                        SupplierName = item.SupplierName,
                        RequestDetails = "_",
                        SupplierContractDetails = "_",
                        ProjectName = item.ProjectName,
                        UnitName = "_",
                    });
                }

                
            }
            return vmExpenses;
        }

        public ExpensesReportResult BuildExpensesReport(CreateExpensesReportViewModel model)
        {
            var items = RBySupplier(model);
            var total = items.Sum(item => item.Amount);
            if (model.UnitId == 0)
                return new ExpensesReportResult(items, total, false, 0, total);

            var unitShare = UnitShareFromProjectExp(model);
            return new ExpensesReportResult(items, total, true, unitShare, total + unitShare);
        }



        public EditExpensesViewModel GetEditViewModel(int? id, string type)
        {
            if (!TryParseSource(type, out var sourceType))
                throw new ArgumentException("The expense source type is invalid.", nameof(type));

            if (sourceType == ExpenseSourceType.SupplierContract)
            {
                var contract = _unitOfWork.SupplierContractRepository.Get((int)id);

                return new EditExpensesViewModel
                {
                    NoOfPayment = contract.NOOfPayment,
                    SupplierContractId = contract.Id,
                    SupplierId = contract.SupplierId,
                    Type = type,
                    Amount = contract.Amount

                };
            }
            else
            {
                var request = _unitOfWork.RequestRepository.Get((int)id);

                return new EditExpensesViewModel
                {
                    Type = type,
                    SupplierId = request.SupplierId ?? 0,
                    NoOfPayment = request.NOOfPayment,
                    RequestId = request.Id,
                    Amount = request.Amount
                };
            }
        }


        public decimal UnitShareFromProjectExp(CreateExpensesReportViewModel model)
        {
            var numberOfUnit = _unitOfWork.UnitRepository.CountByProject(model.ProjectId);
            if (numberOfUnit == 0) return 0;
            var projectModel = new CreateExpensesReportViewModel
            {
                ProjectId = model.ProjectId,
                UnitId = 0,
                SupplierId = model.SupplierId,
                FromDate = model.FromDate,
                ToDate = model.ToDate,
                State = model.State,
                Account = model.Account
            };
            var projectExpenses = RBySupplier(projectModel).Where(n => n.UnitName == "_").Sum(n => n.Amount);
            return projectExpenses / numberOfUnit;
        }

        //-------------------------EXEL EXPORT-------------------------------
        public List<ExpensesExelViewModel> ChangeToExpensesExelViewMOdel(List<ViewExpensesReportViewModel> ExpesnsesReportVM)
        {
            string type;
            List<ExpensesExelViewModel> ExelExpensesList = new List<ExpensesExelViewModel>();

            foreach (var item in ExpesnsesReportVM)
            {

                if (item.RequestDetails == "DETAILS")
                {
                    type = "Request";
                }
                else if (item.SupplierContractDetails == "DETAILS")
                {
                    type = "Contract";
                }
                else
                {
                    type = "Employee";
                }
                ExelExpensesList.Add(new ExpensesExelViewModel
                {
                    SupplierName = item.SupplierName,
                    UnitName = item.UnitName,
                    Employee = item.Employee,
                    Account = item.AccountName,
                    ProjectName = item.ProjectName,
                    Amount = item.Amount,
                    Date = item.Date,
                    Id = item.Id,
                    State = item.State,
                    Type = type
                });
            }

            return ExelExpensesList;
        }





        #region Home
        public List<ViewExpensesToCloseViewModel> GetExpensesToPay(DateTime Now, DateTime AddMonths)
        {
            var dbExpenses = _unitOfWork.ExpensesRepository.GetExpensesToPay(Now, AddMonths);

            List<ViewExpensesToCloseViewModel> vmList = new List<ViewExpensesToCloseViewModel>();
            ViewSupplierViewModel supplier = new ViewSupplierViewModel();
            string supplierName;
            string phoneNumber;
            string phoneNumber2;
            foreach (var item in dbExpenses)
            {

                if (item.SupplierContract != null)
                {
                    supplierName = item.SupplierContract.Supplier.Name;
                    phoneNumber = item.SupplierContract.Supplier.PhoneNumber;
                    phoneNumber2 = item.SupplierContract.Supplier.PhoneNumber2;
                }
                else
                {
                    supplierName = item.Request.Supplier.Name;
                    phoneNumber = item.Request.Supplier.PhoneNumber;
                    phoneNumber2 = item.Request.Supplier.PhoneNumber2;
                }

                vmList.Add(new ViewExpensesToCloseViewModel
                {
                    Id = item.Id,
                    Ammount = item.Amount,
                    Date = item.Date,
                    PhoneNumber = phoneNumber,
                    PhoneNumber2 = phoneNumber2,
                    SupplierName = supplierName
                }
                );

            }
            return vmList;
        }
        #endregion

        public ClearExpensesViewModel GetExpensesToClear(int id)
        {
            var dbExp = _unitOfWork.ExpensesRepository.GetExpensesToClear(id);
            string projectName;
            string expensesType;


            if (dbExp.Request != null)
            {
                projectName = dbExp.Request.Project.Name;
                expensesType = "Request";
            }
            else
            {
                projectName = dbExp.SupplierContract.Project.Name;
                expensesType = "Supplier Contract";
            }


            return new ClearExpensesViewModel
            {
                BankAccountId = dbExp.BankAccountsId,
                Id = dbExp.Id,
                Version = dbExp.Version,
                ProjectName = projectName,
                ExpensesType = expensesType
            };
        }

        #region Reports
        public List<ViewProjectExpensesReportViewModel> ProjectExpensesReport(CreateProjectExpensesReportViewModel model)
        {
            var unitsForProject = _unitOfWork.UnitRepository.GetAllUnitbyProjectId(model.ProjectId);
            var expenseAmounts = _unitOfWork.ExpensesRepository.GetProjectExpenseAmounts(model);
            var totalContractExp = expenseAmounts.Where(row => row.IsContract).Sum(row => row.Amount);
            var totalRequestExp = expenseAmounts.Where(row => row.IsProjectRequest).Sum(row => row.Amount);
            var totalSalaryExp = GetTotalSalaryExpForProject(model);
            var numberOfUnits = unitsForProject.Count();
            var generalExp = numberOfUnits == 0
                ? 0
                : (totalContractExp + totalRequestExp + totalSalaryExp) / numberOfUnits;
            var amountsByUnit = expenseAmounts
                .Where(row => row.UnitId.HasValue)
                .GroupBy(row => row.UnitId.GetValueOrDefault())
                .ToDictionary(group => group.Key, group => new
                {
                    Total = group.Sum(row => row.Amount),
                    Refund = group.Where(row => row.RequestSupplierId == 1008).Sum(row => row.Amount),
                    NonRefund = group.Where(row => row.RequestSupplierId != 1008).Sum(row => row.Amount)
                });

            List<ViewProjectExpensesReportViewModel> projectExpensesList = new List<ViewProjectExpensesReportViewModel>();

            foreach (var item in unitsForProject)
            {
                var unitAmounts = amountsByUnit.GetValueOrDefault(item.Id);
                var unitExp = unitAmounts?.Total ?? 0;
                var refundMoneyExp = unitAmounts?.Refund ?? 0;
                var nonRefundMoneyExp = unitAmounts?.NonRefund ?? 0;

                projectExpensesList.Add(new ViewProjectExpensesReportViewModel
                {
                    UnitId = item.Id,
                    GeneralExpenses = generalExp,
                    UnitExpenses = unitExp,
                    TotalExpenses = generalExp + unitExp,
                    UnitNumber = item.Name,

                    RefundMoneyExp = refundMoneyExp,
                    NonRefundMoeyExp = nonRefundMoneyExp
                });
            }

            return projectExpensesList;
        }
        public List<ViewSupplierExpensesReportViewModel> SupplierExpensesReport(CreateSupplierExpensesReportViewModel model)
        {
            string project = "_";
            string unit = "_";
            var i = 1;
            //string service = "_";
            var ExpensesForSupplier = _unitOfWork.ExpensesRepository.GetExpensesForSupplier(model);
            List<ViewSupplierExpensesReportViewModel> supplierExpensesList = new List<ViewSupplierExpensesReportViewModel>();

            foreach (var item in ExpensesForSupplier)
            {
                if (item.Request != null)
                {
                    project = item.Request.Project.Name;
                    //service = item.Request.Supplier.TypeOfService.Name;
                    if (item.Request.Unit != null)
                    {
                        unit = item.Request.Unit.Name;
                    }
                    else
                    {
                        unit = "_";
                    }
                }
                else
                {
                    unit = "_";
                    //service = item.SupplierContract.Supplier.TypeOfService.Name;
                    project = item.SupplierContract.Project.Name;
                }
                supplierExpensesList.Add(new ViewSupplierExpensesReportViewModel
                {
                    Incrment = i++,
                    Project = project,
                    Unit = unit,
                    //Service = service,
                    Amount = item.Amount,
                    Date = item.Date
                });
            }

            return supplierExpensesList;
        }

        public List<ViewDebtsReportViewModel> DebitsReport(CreateDebitsReportViewModel model)
        {
            var dbList = _unitOfWork.ExpensesRepository.DebitsReport(model);

            List<ViewDebtsReportViewModel> vmList = new List<ViewDebtsReportViewModel>();
            string project;

            foreach (var item in dbList)
            {

                if (item.SupplierContract != null)
                {
                    project = item.SupplierContract.Project.Name;
                }
                else
                {
                    project = item.Request.Project.Name;
                }

                vmList.Add(new ViewDebtsReportViewModel
                {
                    Account = item.BankAccounts.AccountName,
                    Ammount = item.Amount,
                    Date = item.Date,
                    Project = project
                });
            }

            return vmList;
        }

        public DebitsReportResult BuildDebitsReport(CreateDebitsReportViewModel model)
        {
            var items = DebitsReport(model);
            return new DebitsReportResult(items, items.Sum(item => item.Ammount));
        }

        #endregion

        #region general Func

        private List<ViewExpensesReportViewModel> GetSalaryExpForProject(CreateProjectExpensesReportViewModel model)
        {
            return _unitOfWork.SalaryRepository.GetClearedExpensesForProject(model).ToList();
        }
        private decimal GetTotalSalaryExpForProject(CreateProjectExpensesReportViewModel model)
        {
            return _unitOfWork.SalaryRepository.GetClearedAmountsForProject(
                    model.ProjectId,
                    model.FromDate,
                    model.ToDate)
                .Sum();
        }

        public decimal GetExpencesValueForUnit(CreateProjectExpensesReportViewModel model)
        {
            var numberOfUnits = _unitOfWork.UnitRepository.CountByProject(model.ProjectId);
            var expenseAmounts = _unitOfWork.ExpensesRepository.GetProjectExpenseAmounts(model);
            var totalContractExp = expenseAmounts.Where(row => row.IsContract).Sum(row => row.Amount);
            var totalRequestExp = expenseAmounts.Where(row => row.IsProjectRequest).Sum(row => row.Amount);
            var totalSalaryExp = GetTotalSalaryExpForProject(model);
            var generalExp = numberOfUnits == 0
                ? 0
                : (totalContractExp + totalRequestExp + totalSalaryExp) / numberOfUnits;
            var unitExpences = expenseAmounts
                .Where(row => row.UnitId == model.UnitId)
                .Sum(row => row.Amount);

            return unitExpences + generalExp;
        }

        public void CreateExpensesForRequest(CreateRequestViewModel request)
            => _expenseScheduleService.CreateSubmittedRequestSchedule(request);

        private static bool TryParseSource(string? value, out ExpenseSourceType sourceType)
        {
            if (string.Equals(value, "contract", StringComparison.OrdinalIgnoreCase))
            {
                sourceType = ExpenseSourceType.SupplierContract;
                return true;
            }

            if (string.Equals(value, "request", StringComparison.OrdinalIgnoreCase))
            {
                sourceType = ExpenseSourceType.Request;
                return true;
            }

            sourceType = default;
            return false;
        }
        #endregion

    }
}
