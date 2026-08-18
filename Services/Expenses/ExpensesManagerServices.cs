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
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Supplier;

namespace HossamFullAuth.Services.Expenses
{
    public class ExpensesManagerServices : IExpensesManagerServices
    {
        private readonly IUnitOfWork _unitOfWork;
        public ExpensesManagerServices(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public void ChangeDeleteSatatforExpensesByContract(int? id)
        {
            _unitOfWork.ExpensesRepository.ChangeDeleteSatatforExpensesByContract(id);
            _unitOfWork.CommitChanges();
        }

        public void ChangeDeleteSatatforExpensesByRequest(int? id)
        {
            _unitOfWork.ExpensesRepository.ChangeDeleteSatatforExpensesByRequest(id);
            _unitOfWork.CommitChanges();
        }



        public bool CreateExpensesForContract(int? supplierContractId)
        {
            if (!supplierContractId.HasValue)
            {
                return false;
            }

            var supplierContract = _unitOfWork.SupplierContractRepository.Get(supplierContractId.Value);
            if (supplierContract == null)
            {
                return false;
            }

            int countOfDonePayment = supplierContract.Expensess.Count;
            int noOfPay = supplierContract.NOOfPayment - countOfDonePayment;
            //int noOfPay = _unitOfWork.SupplierContractRepository.Get((int)supplierContractId).NOOfPayment;

            Models.Entities.Expenses dbExpenses = new Models.Entities.Expenses
            {
                Amount = 0,
                Date = DateTime.Today,
                IsDone = false,
                SupplierContractId = supplierContractId
            };

            for (int i = 0; i < noOfPay; i++)
            {
                _unitOfWork.ExpensesRepository.Add(dbExpenses);
                _unitOfWork.CommitChanges();
            }

            return true;
        }

        public bool CreateExpensesForRequest(int? requestId)
        {
            if (!requestId.HasValue)
            {
                return false;
            }

            var request = _unitOfWork.RequestRepository.Get(requestId.Value);
            if (request == null)
            {
                return false;
            }

            int countOfDonePayment = request.Expensess.Count;
            int noOfPay = request.NOOfPayment - countOfDonePayment;

            Models.Entities.Expenses dbExpenses = new Models.Entities.Expenses
            {
                Amount = 0,
                Date = DateTime.Today,
                IsDone = false,
                RequestId = requestId
            };

            for (int i = 0; i < noOfPay; i++)
            {
                _unitOfWork.ExpensesRepository.Add(dbExpenses);
                _unitOfWork.CommitChanges();
            }

            return true;
        }

        public void DeleteAllExpensesForContract(int? id)
        {
            _unitOfWork.ExpensesRepository.DeleteAllExpensesForContract(id);
            _unitOfWork.CommitChanges();
        }

        public void DeleteAllExpensesForRequest(int? id)
        {
            _unitOfWork.ExpensesRepository.DeleteAllExpensesForRequest(id);
            _unitOfWork.CommitChanges();
        }

        public void EditExpenses(ViewExpensesViewModel expenses, string serverPath)
        {
            var ex = _unitOfWork.ExpensesRepository.Get(expenses.Id);
            ex.Amount = expenses.Amount;
            ex.Date = expenses.Date;
            ex.Description = expenses.Description;
            ex.IsDone = expenses.IsDone;
            ex.ApprovalAtt = AttachmentService.CheckFileAbleToSave(expenses.UploadApprovalAtt) ? AttachmentService.SaveImg(expenses.UploadApprovalAtt, serverPath, "Expenses") : null;
            ex.ReceiptAtt = AttachmentService.CheckFileAbleToSave(expenses.UploadReceiptAtt) ? AttachmentService.SaveImg(expenses.UploadReceiptAtt, serverPath, "Expenses") : null;
            _unitOfWork.CommitChanges();

        }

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
                        SupplierId = item.Request.SupplierId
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
            var expenses = string.Equals(type, "contract", StringComparison.OrdinalIgnoreCase)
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

        public bool ChangePaymentCount(int? id, string type, int numberOfPayments)
        {
            if (!id.HasValue || numberOfPayments < 0)
                return false;

            if (string.Equals(type, "contract", StringComparison.OrdinalIgnoreCase))
            {
                if (!_unitOfWork.SupplierContractRepository.IsExist(id.Value)) return false;
                DeleteAllExpensesForContract(id);
                _unitOfWork.SupplierContractRepository.EditNoOfPayment(id, numberOfPayments);
                _unitOfWork.CommitChanges();
                return CreateExpensesForContract(id);
            }
            if (string.Equals(type, "request", StringComparison.OrdinalIgnoreCase))
            {
                if (!_unitOfWork.RequestRepository.IsExist(id.Value)) return false;
                DeleteAllExpensesForRequest(id);
                _unitOfWork.RequestRepository.EditNoOfPayment(id, numberOfPayments);
                _unitOfWork.CommitChanges();
                return CreateExpensesForRequest(id);
            }
            return false;
        }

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

            if (type == "contract")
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
                    SupplierId = request.SupplierId,
                    NoOfPayment = request.NOOfPayment,
                    RequestId = request.Id,
                    Amount = request.Amount
                };
            }
        }


        public decimal UnitShareFromProjectExp(CreateExpensesReportViewModel model)
        {
            var numberOfUnit = _unitOfWork.UnitRepository.GetAll().Where(n => n.ProjectId == model.ProjectId).Count();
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

        #region ClearExpenses
        //-----------------------Clear Expenes--------------------------------

        public ClearExpensesViewModel ClearExpenses(ClearExpensesViewModel model, string path)
        {
            UploadAttachment(model, path);
            var expenses = _unitOfWork.ExpensesRepository.ClearExpenses(model.Id, (int)model.BankAccountId);
            _unitOfWork.BankAccountRepository.SubtractFromAccount((int)expenses.BankAccountsId, expenses.Amount);
            _unitOfWork.CommitChanges();
            ClearExpensesViewModel vmExp;
            if (expenses.SupplierContract != null)
            {
                vmExp = new ClearExpensesViewModel
                {
                    SupplierContract = new ViewSupplierContractViewModel { SupplierContractId = expenses.SupplierContractId }
                };
            }
            else
            {
                vmExp = new ClearExpensesViewModel
                {
                    Request = new ViewRequestViewModel { Id = (int)expenses.RequestId }
                };
            }


            return vmExp;
        }

        public ClearExpensesWorkflowResult ClearExpensesAndResolveDestination(
            ClearExpensesViewModel model,
            string path)
        {
            using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
            var expenses = ClearExpenses(model, path);
            if (string.Equals(model.Path, "home", StringComparison.OrdinalIgnoreCase))
            {
                transaction.Commit();
                return new ClearExpensesWorkflowResult(true);
            }

            if (expenses.SupplierContract != null)
            {
                transaction.Commit();
                return new ClearExpensesWorkflowResult(
                    false,
                    expenses.SupplierContract.SupplierContractId,
                    "contract");
            }

            if (expenses.Request == null)
            {
                throw new InvalidOperationException(
                    "The cleared expense is not linked to a supplier contract or request.");
            }

            UpdateRequestPaymentState(expenses.Request.Id);
            transaction.Commit();
            return new ClearExpensesWorkflowResult(false, expenses.Request.Id, "request");
        }

        private void UpdateRequestPaymentState(int requestId)
        {
            var hasUnpaidExpenses = _unitOfWork.ExpensesRepository
                .GetExpensesForRequest(requestId)
                .Any(expense => !expense.IsDone);
            var request = _unitOfWork.RequestRepository.Get(requestId)
                ?? throw new InvalidOperationException("The related request no longer exists.");

            if (!hasUnpaidExpenses)
            {
                if (request.State == Models.Enums.StateOfRequest.CompletedNotPaid)
                {
                    request.State = Models.Enums.StateOfRequest.completed;
                }
                else if (request.State == Models.Enums.StateOfRequest.inprogress)
                {
                    request.State = Models.Enums.StateOfRequest.PaidNotCompleted;
                }
            }
            else if (request.State == Models.Enums.StateOfRequest.PaidNotCompleted)
            {
                request.State = Models.Enums.StateOfRequest.inprogress;
            }
            else if (request.State == Models.Enums.StateOfRequest.completed)
            {
                request.State = Models.Enums.StateOfRequest.CompletedNotPaid;
            }

            _unitOfWork.CommitChanges();
        }

        public bool UploadAttachment(ClearExpensesViewModel model, string serverPath)
        {
            var ex = _unitOfWork.ExpensesRepository.Get(model.Id);
            ex.ApprovalAtt = AttachmentService.CheckFileAbleToSave(model.UploadApprovalAtt) ? AttachmentService.SaveImg(model.UploadApprovalAtt, serverPath, "Expenses") : null;
            ex.ReceiptAtt = AttachmentService.CheckFileAbleToSave(model.UploadReceiptAtt) ? AttachmentService.SaveImg(model.UploadReceiptAtt, serverPath, "Expenses") : null;
            _unitOfWork.CommitChanges();
            return true;
        }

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
                ProjectName = projectName,
                ExpensesType = expensesType
            };
        }

        public ViewExpensesViewModel UnClearExpenses(int id)
        {
            var expenses = _unitOfWork.ExpensesRepository.UnClearExpenses(id);
            _unitOfWork.BankAccountRepository.AddToAccount((int)expenses.BankAccountsId, expenses.Amount);
            _unitOfWork.CommitChanges();


            ViewExpensesViewModel vmExp;
            if (expenses.SupplierContract != null)
            {
                vmExp = new ViewExpensesViewModel
                {
                    SupplierContract = new ViewSupplierContractViewModel { SupplierContractId = expenses.SupplierContractId }
                };
            }
            else
            {
                vmExp = new ViewExpensesViewModel
                {
                    Request = new ViewRequestViewModel { Id = (int)expenses.RequestId }
                };
            }


            return vmExp;
        }


        #endregion


        #region Reports
        public List<ViewProjectExpensesReportViewModel> ProjectExpensesReport(CreateProjectExpensesReportViewModel model)
        {
            decimal generalExp;
            var unitsForProject = _unitOfWork.UnitRepository.GetAllUnitbyProjectId(model.ProjectId);

            var contractExpensesForProject = _unitOfWork.ExpensesRepository.GetContractExpensesForProject(model);
            decimal totalContractExp = contractExpensesForProject.Sum(n => n.Amount);

            var requestExpensesForProject = _unitOfWork.ExpensesRepository.GetRequestExpensesForProject(model);
            decimal totalRequestExp = requestExpensesForProject.Sum(n => n.Amount);

            var totalSalaryExp = GetTotalSalaryExpForProject(model);

            int nuberOfUnit = unitsForProject.Count();
            if (nuberOfUnit != 0)
            {
                generalExp = (totalContractExp / nuberOfUnit) + (totalRequestExp / nuberOfUnit) + (totalSalaryExp / nuberOfUnit);
            }
            else
            {
                generalExp = 0;
            }

            List<ViewProjectExpensesReportViewModel> projectExpensesList = new List<ViewProjectExpensesReportViewModel>();

            foreach (var item in unitsForProject)
            {
                model.UnitId = item.Id;
                var expensesForUnit = _unitOfWork.ExpensesRepository.GetExpensesForUnit(model);
                var unitExp = expensesForUnit.Sum(n => n.Amount);

                var refundMoneyForUnit = _unitOfWork.ExpensesRepository.GetRefundMoneyExpensesForUnit(model);
                var refundMoneyExp = refundMoneyForUnit.Sum(n => n.Amount);

                var NonRefundMoneyForUnit = _unitOfWork.ExpensesRepository.GetExpensesWithoutRefundMoneyForUnit(model);
                var NonRefundMoneyExp = NonRefundMoneyForUnit.Sum(n => n.Amount);

                projectExpensesList.Add(new ViewProjectExpensesReportViewModel
                {
                    UnitId = model.UnitId,
                    GeneralExpenses = generalExp,
                    UnitExpenses = unitExp,
                    TotalExpenses = generalExp + unitExp,
                    UnitNumber = item.Name,

                    RefundMoneyExp = refundMoneyExp,
                    NonRefundMoeyExp = NonRefundMoneyExp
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
            var myList = (from sal in _unitOfWork.SalaryRepository.GetAllNotDeleted().Where(n => n.State == "Clear" && n.Date >= model.FromDate && n.Date <= model.ToDate)
                          join emp in _unitOfWork.EmployeeRepository.GetAll() on sal.EmployeeId equals emp.Id
                          join pr in _unitOfWork.ProjectRepository.GetAllNotDeleted() on sal.BankAccountsId equals pr.BankAccountsId
                          join bankAcc in _unitOfWork.BankAccountRepository.GetAllNotDeleted() on pr.BankAccountsId equals bankAcc.Id
                          where pr.Id == model.ProjectId
                          select new ViewExpensesReportViewModel
                          {
                              Amount = sal.Ammount,
                              AccountName = bankAcc.AccountName,
                              State = "Clear",
                              Date = sal.Date,
                              SupplierName = "Salary",
                              RequestDetails = "_",
                              SupplierContractDetails = "_",
                              ProjectName = pr.Name,
                              UnitName = "_",
                              Employee = emp.Name
                          }).ToList();

            return myList;
        }
        private decimal GetTotalSalaryExpForProject(CreateProjectExpensesReportViewModel model)
        {
            var myList = (from sal in _unitOfWork.SalaryRepository.GetAllNotDeleted().Where(n => n.State == "Clear" && n.Date >= model.FromDate && n.Date <= model.ToDate)
                          join pr in _unitOfWork.ProjectRepository.GetAllNotDeleted()
                          on sal.BankAccountsId equals pr.BankAccountsId
                          where pr.Id == model.ProjectId
                          select new
                          {
                              Ammount = sal.Ammount
                          });

            return myList.Sum(n => n.Ammount);
        }

        public decimal GetExpencesValueForUnit(CreateProjectExpensesReportViewModel model)
        {
            decimal generalExp;
            var unitsForProject = _unitOfWork.UnitRepository.GetAllUnitbyProjectId(model.ProjectId);

            var contractExpensesForProject = _unitOfWork.ExpensesRepository.GetContractExpensesForProject(model);
            decimal totalContractExp = contractExpensesForProject.Sum(n => n.Amount);

            var requestExpensesForProject = _unitOfWork.ExpensesRepository.GetRequestExpensesForProject(model);
            decimal totalRequestExp = requestExpensesForProject.Sum(n => n.Amount);

            var totalSalaryExp = GetTotalSalaryExpForProject(model);

            int nuberOfUnit = unitsForProject.Count();
            if (nuberOfUnit != 0)
            {
                generalExp = (totalContractExp / nuberOfUnit) + (totalRequestExp / nuberOfUnit) + (totalSalaryExp / nuberOfUnit);
            }
            else
            {
                generalExp = 0;
            }

            var unitExpences = _unitOfWork.ExpensesRepository.GetExpensesForUnit(model).Sum(n => n.Amount);

            return unitExpences + generalExp;
        }

        public void CreateExpensesForRequest(CreateRequestViewModel request)
        {

            foreach (var item in request.Expenses)
            {
                Models.Entities.Expenses dbExpenses = new Models.Entities.Expenses
                {
                    Amount = item.Amount,
                    Date = item.Date,
                    IsDone = item.IsDone,
                    RequestId = request.Id,
                    Description = item.Description,
                    BankAccountsId = item.BankAccountsId
                };

                _unitOfWork.ExpensesRepository.Add(dbExpenses);
                _unitOfWork.CommitChanges();
            }
        }
        #endregion

    }
}
