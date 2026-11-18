using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.Unit;
using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using Microsoft.Extensions.Logging;
using System.Data;

namespace HossamFullAuth.Services.Request
{
    public class RequestManagerService : IRequestManagerService
    {
        private readonly IExpenseScheduleService _expenseScheduleService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<RequestManagerService> _logger;
        public RequestManagerService(
            IUnitOfWork unitOfWork,
            IExpenseScheduleService expenseScheduleService,
            ILogger<RequestManagerService> logger)
        {
            _unitOfWork = unitOfWork;
            _expenseScheduleService = expenseScheduleService;
            _logger = logger;
        }

        public Models.Entities.Request CreateRequestForSupplier(CreateRequestViewModel request)
        {
            var isPaid = !request.Expenses.Any(n => n.IsDone == false);
            if (request.ServiceState == "complete")
            {
                if (isPaid)
                {
                    request.State = Models.Enums.StateOfRequest.completed;
                }
                else
                {
                    request.State = Models.Enums.StateOfRequest.CompletedNotPaid;
                }
            }
            else if (request.ServiceState == "notComplete")
            {
                if (isPaid)
                {
                    request.State = Models.Enums.StateOfRequest.PaidNotCompleted;
                }
                else
                {
                    request.State = Models.Enums.StateOfRequest.inprogress;
                }
            }

            var newRequest = new Models.Entities.Request
            {
                Date = DateTime.Now,
                Description = request.Description,
                NOOfPayment = request.NOOfPayment,
                SupplierId = request.SupplierId,
                Type = request.Type,
                ProjectId = request.ProjectId,
                UnitId = request.UnitId,
                Amount = request.Amount,
                TypeOfServiceId = request.TypeOfServiceId,
                State = request.State,
                CompletedDate = request.State == Models.Enums.StateOfRequest.completed
                    ? DateTime.Now
                    : null
            };

            using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                var dbNewRequest = _unitOfWork.RequestRepository.Add(newRequest);
                // The generated request ID is required by the expense schedule rows.
                _unitOfWork.CommitChanges();
                if (!_expenseScheduleService.QueueForRequest(dbNewRequest.Id))
                    throw new InvalidOperationException("The request expense schedule could not be created.");
                _unitOfWork.CommitChanges();
                transaction.Commit();
                return dbNewRequest;
            }
            catch (Exception exception)
            {
                transaction.Rollback();
                _logger.LogError(exception,
                    "Supplier request creation rolled back for supplier {SupplierId}", request.SupplierId);
                throw;
            }
        }

        public List<ViewRequestViewModel> GetAllRequestForSupplier(int id)
        {

            ViewModels.Unit.ViewUnitViewModel u;
            var requestList = _unitOfWork.RequestRepository.GetAllForSupplier(id);

            List<ViewRequestViewModel> vmRequestList = new List<ViewRequestViewModel>();
            foreach (var item in requestList)
            {
                if (item.Unit != null)
                {
                    u = new ViewModels.Unit.ViewUnitViewModel { Name = item.Unit.Name };
                }
                else
                {
                    u = new ViewModels.Unit.ViewUnitViewModel { Name = "_" };
                }
                vmRequestList.Add(new ViewRequestViewModel
                {
                    Date = item.Date,
                    Description = item.Description,
                    Expenses = item.Expensess,
                    Id = item.Id,
                    ProjectId = item.ProjectId,
                    UnitId = item.UnitId,
                    NOOfPayment = item.NOOfPayment,
                    Project = new ViewModels.Project.ViewProjectViewModel { Name = item.Project.Name },
                    Unit = u,
                    State = item.State,
                    Type = item.Type,
                    SupplierId = item.SupplierId ?? 0,
                    Supplier = new ViewModels.Supplier.ViewSupplierViewModel { Name = item.Supplier?.Name ?? "Unassigned" }

                });
            }
            return vmRequestList;
        }

        public ViewRequestViewModel? Get(int id)
        {
            var request = _unitOfWork.RequestRepository.Get(id);
            if (request == null) return null;
            return new ViewRequestViewModel
            {
                Amount = request.Amount,
                Date = request.Date,
                ProjectId = request.ProjectId,
                UnitId = request.UnitId,
                SupplierId = request.SupplierId ?? 0,
                Description = request.Description,
                Id = request.Id,
                State = request.State
            };
        }

        public RequestLookupOptions GetLookupOptions()
        {
            return new RequestLookupOptions(
                _unitOfWork.ProjectRepository.GetAllNotDeleted()
                    .Select(project => project.ProjectModelToViewModel()).ToList(),
                _unitOfWork.SupplierRepository.GetAllNotDeleted()
                    .Select(supplier => new ViewModels.Supplier.ViewSupplierViewModel
                    {
                        Id = supplier.Id,
                        Name = supplier.Name
                    }).ToList());
        }

        public RequestEditResult EditRequest(ViewRequestViewModel request)
        {
            string serviceState = request.ServiceState;
            var dbRequest = _unitOfWork.RequestRepository.Get(request.Id);
            if (dbRequest == null)
            {
                return RequestEditResult.Missing();
            }
            if (dbRequest.CoverageType != null) return RequestEditResult.Failure("Use the maintenance supervision workflow to change this request.");
            var previousState = dbRequest.State;

            if (dbRequest.ProjectId != request.ProjectId
                && _unitOfWork.ExpensesRepository.HasFinancialPostingHistoryForRequest(dbRequest.Id))
                return RequestEditResult.Failure(
                    "This source cannot be changed because one or more related expenses already have financial posting history.");

            dbRequest.Amount = request.Amount;
            dbRequest.Date = request.Date;
            dbRequest.Description = request.Description;
            dbRequest.ProjectId = request.ProjectId;
            if (serviceState == "complete")
            {
                switch (dbRequest.State)
                {
                    case Models.Enums.StateOfRequest.completed:
                    case Models.Enums.StateOfRequest.PaidNotCompleted:
                        dbRequest.State = Models.Enums.StateOfRequest.completed;
                        break;
                    case Models.Enums.StateOfRequest.CompletedNotPaid:
                    case Models.Enums.StateOfRequest.inprogress:
                    case Models.Enums.StateOfRequest.EmailSent:
                        dbRequest.State = Models.Enums.StateOfRequest.CompletedNotPaid;
                        break;
                }
            }
            else if (serviceState == "notComplete")
            {
                switch (dbRequest.State)
                {
                    case Models.Enums.StateOfRequest.completed:
                    case Models.Enums.StateOfRequest.PaidNotCompleted:
                        dbRequest.State = Models.Enums.StateOfRequest.PaidNotCompleted;
                        break;
                    case Models.Enums.StateOfRequest.CompletedNotPaid:
                    case Models.Enums.StateOfRequest.inprogress:
                    case Models.Enums.StateOfRequest.EmailSent:
                        dbRequest.State = Models.Enums.StateOfRequest.inprogress;
                        break;
                }
            }
            else if (serviceState == "emailSent")
            {
                dbRequest.State = Models.Enums.StateOfRequest.EmailSent;
            }
            RequestCompletionTracking.ApplyTransition(dbRequest, previousState, DateTime.Now);
            _unitOfWork.CommitChanges();
            return RequestEditResult.Success();
        }

        public void EditNoOfPayment(int? id, int noOfPayment)
        {
            _unitOfWork.RequestRepository.EditNoOfPayment(id, noOfPayment);
            _unitOfWork.CommitChanges();
        }

        public bool RemoveRequest(int id)
        {
            if (!_unitOfWork.RequestRepository.IsExist(id) || _unitOfWork.RequestRepository.Get(id)?.CoverageType != null)
            {
                return false;
            }

            using var transaction = _unitOfWork.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                _unitOfWork.ExpensesRepository.SoftDeleteForRequest(id);
                if (!_unitOfWork.RequestRepository.SoftDeleteRequest(id))
                {
                    transaction.Rollback();
                    return false;
                }

                _unitOfWork.CommitChanges();
                transaction.Commit();
                return true;
            }
            catch (Exception exception)
            {
                transaction.Rollback();
                _logger.LogError(exception,
                    "Supplier request removal rolled back for request {RequestId}", id);
                throw;
            }
        }

        public ViewRequestViewModel? Details(int? id)
        {
            if (!id.HasValue)
            {
                return null;
            }

            var request = _unitOfWork.RequestRepository.GetDetails(id.Value);
            if (request == null)
            {
                return null;
            }

            ViewModels.Unit.ViewUnitViewModel u;

            if (request.Unit != null)
            {
                u = new ViewModels.Unit.ViewUnitViewModel { Name = request.Unit.Name };
            }
            else
            {
                u = new ViewModels.Unit.ViewUnitViewModel { Name = "_" };
            }
            return new ViewRequestViewModel
            {
                Amount = request.Amount,
                Date = request.Date,
                Description = request.Description,
                NOOfPayment = request.NOOfPayment,
                Project = new ViewModels.Project.ViewProjectViewModel { Name = request.Project.Name },
                Unit = u,
                State = request.State,
                Id = request.Id,
                Expenses = request.Expensess,
                Supplier = new ViewModels.Supplier.ViewSupplierViewModel { Name = request.Supplier?.Name ?? "Unassigned" }
            };
        }

        public List<ViewUnitViewModel> UnitsByProjectId(int id)
        {
            var dbUnits = _unitOfWork.UnitRepository.UnitsByProject(id);
            List<ViewUnitViewModel> vmUnits = new List<ViewUnitViewModel>();
            foreach (var item in dbUnits)
            {
                vmUnits.Add(new ViewUnitViewModel
                {
                    Id = item.Id,
                    Name = item.Name
                });
            }
            return vmUnits;
        }

        public void CheckState(int id)
        {
            var notDoneExp = _unitOfWork.ExpensesRepository.GetExpensesForRequest(id).Where(n => n.IsDone == false).ToList();
            var req = _unitOfWork.RequestRepository.Get(id);
            if (req.CoverageType != null) return;
            var previousState = req.State;
            if (notDoneExp.Count() == 0)
            {
                if (req.State == Models.Enums.StateOfRequest.CompletedNotPaid)
                {
                    req.State = Models.Enums.StateOfRequest.completed;
                }
                else if (req.State == Models.Enums.StateOfRequest.inprogress)
                {
                    req.State = Models.Enums.StateOfRequest.PaidNotCompleted;
                }

            }
            else
            {
                if (req.State == Models.Enums.StateOfRequest.PaidNotCompleted)
                {
                    req.State = Models.Enums.StateOfRequest.inprogress;
                }
                else if (req.State == Models.Enums.StateOfRequest.completed)
                {
                    req.State = Models.Enums.StateOfRequest.CompletedNotPaid;
                }
            }
            RequestCompletionTracking.ApplyTransition(req, previousState, DateTime.Now);
            _unitOfWork.CommitChanges();
        }

        public List<ViewRequestViewModel> GetAllRequests()
        {
            //var i = 0;

            //var t = (from exp in _unitOfWork.ExpensesRepository.GetAll()
            //         from acc in _unitOfWork.BankAccountRepository.GetAll().Where(n => n.Id == (exp.BankAccountsId != null ? exp.BankAccountsId : -1))
            //         group new { exp, acc }
            //         by new
            //         {
            //             exp.RequestId
            //         } into g
            //         select new
            //         {
            //             accName = g.Select(n => n.acc.AccountName).Aggregate((current, next) => current + "," + next),
            //             requstId = g.Key.RequestId

            //         }).ToList();

            //var data = (from req in _unitOfWork.RequestRepository.GetAllRequest()
            //            from expg in (from exp in _unitOfWork.ExpensesRepository.GetAll()
            //                          from acc in _unitOfWork.BankAccountRepository.GetAll().Where(n => n.Id == (exp.BankAccountsId != null ? exp.BankAccountsId : -1))
            //                          group new { exp, acc }
            //                          by new
            //                          {
            //                              exp.RequestId
            //                          } into g
            //                          select new
            //                          {
            //                              accName = g.Select(n => n.acc.AccountName).Aggregate((current, next) => current + "," + next),
            //                              requstId = g.Key.RequestId

            //                          }).Where(n => n.requstId == req.Id).DefaultIfEmpty()
            //            select new ViewRequestViewModel
            //            {

            //                //DateStr = item.Date,
            //                Date = req.Date,
            //                Description = req.Description,
            //                //Expenses = item.Expensess,
            //                UniqueColm = req.UniqueColm,
            //                Amount = req.Amount,
            //                Id = req.Id,
            //                ProjectId = req.ProjectId,
            //                UnitId = req.UnitId,
            //                NOOfPayment = req.NOOfPayment,
            //                //Project = new ViewModels.Project.ViewProjectViewModel { Name = req.Project.Name },
            //                //Unit = new ViewModels.Unit.ViewUnitViewModel { Name = req.Unit != null ? req.Unit.Name : "_" },
            //                State = req.State,
            //                Type = req.Type,
            //                //Supplier = new ViewModels.Supplier.ViewSupplierViewModel { Name = req.Supplier.Name },
            //                SupplierId = req.SupplierId,
            //                //TypeOfService = new ViewModels.TypeOfService.ViewTypeOfServiceViewModel { Name = req.TypeOfService.Name },
            //                BankAccount = expg != null ?  expg.accName : "_",
            //                Incrment = ++i
            //            }

            //                          );


            var dbList = _unitOfWork.RequestRepository.GetAllRequest();

            //var dbList = _unitOfWork.RequestRepository.GetAllNotDeleted();
            ViewModels.Unit.ViewUnitViewModel u;
            List<ViewRequestViewModel> vmRequestList = new List<ViewRequestViewModel>();
            var i = 0;
            foreach (var item in dbList)
            {
                var accountNames = item.Expensess
                    .Where(expense => !expense.IsDeleted && expense.BankAccounts != null)
                    .Select(expense => expense.BankAccounts?.AccountName)
                    .OfType<string>()
                    .ToList();

                if (item.Unit != null)
                {
                    u = new ViewModels.Unit.ViewUnitViewModel { Name = item.Unit.Name };
                }
                else
                {
                    u = new ViewModels.Unit.ViewUnitViewModel { Name = "_" };
                }
                vmRequestList.Add(new ViewRequestViewModel
                {

                    //DateStr = item.Date,
                    Date = item.Date,
                    Description = item.Description,
                    //Expenses = item.Expensess,
                    UniqueColm = item.UniqueColm,
                    Amount = item.Amount,
                    Id = item.Id,
                    ProjectId = item.ProjectId,
                    UnitId = item.UnitId,
                    NOOfPayment = item.NOOfPayment,
                    Project = new ViewModels.Project.ViewProjectViewModel { Name = item.Project.Name },
                    Unit = u,
                    State = item.State,
                    Type = item.Type,
                    Supplier = new ViewModels.Supplier.ViewSupplierViewModel { Name = item.Supplier?.Name ?? "Unassigned" },
                    SupplierId = item.SupplierId ?? 0,
                    TypeOfService = new ViewModels.TypeOfService.ViewTypeOfServiceViewModel { Name = item.TypeOfService.Name },
                    BankAccount = string.Join(",", accountNames),
                    Incrment = ++i
                });
            }
            return vmRequestList;

            //return data.ToList();
        }

        public List<ViewRequestViewModel> GetAllByUniqueId(string id)
        {
            var dbList = _unitOfWork.RequestRepository.GetAllByUniqueId(id);
            ViewModels.Unit.ViewUnitViewModel u;
            List<ViewRequestViewModel> vmRequestList = new List<ViewRequestViewModel>();
            foreach (var item in dbList)
            {
                if (item.Unit != null)
                {
                    u = new ViewModels.Unit.ViewUnitViewModel { Name = item.Unit.Name };
                }
                else
                {
                    u = new ViewModels.Unit.ViewUnitViewModel { Name = "_" };
                }
                vmRequestList.Add(new ViewRequestViewModel
                {
                    Date = item.Date,
                    Description = item.Description,
                    Expenses = item.Expensess,
                    UniqueColm = item.UniqueColm,
                    Id = item.Id,
                    ProjectId = item.ProjectId,
                    UnitId = item.UnitId,
                    NOOfPayment = item.NOOfPayment,
                    Project = new ViewModels.Project.ViewProjectViewModel { Name = item.Project.Name },
                    Unit = u,
                    State = item.State,
                    Type = item.Type,
                    Supplier = new ViewModels.Supplier.ViewSupplierViewModel { Name = item.Supplier?.Name ?? "Unassigned", Email = item.Supplier?.Email ?? string.Empty },
                    SupplierId = item.SupplierId ?? 0
                });
            }
            return vmRequestList;
        }

        public List<ViewRequestReportViewModel> RequestReport(CreateRequestReportViewModel model)
        {
            string unitName = "_";

            var dbRequests = _unitOfWork.RequestRepository.RequestReport(model);
            List<ViewRequestReportViewModel> vmRequests = new List<ViewRequestReportViewModel>();


            foreach (var item in dbRequests)
            {
                if (item.Unit != null)
                {
                    unitName = item.Unit.Name;
                }

                vmRequests.Add(new ViewRequestReportViewModel
                {
                    Id = item.Id,
                    Date = item.Date,
                    ProjectName = item.Project.Name,
                    SupplierName = item.Supplier?.Name ?? "Unassigned",
                    UniqueColm = item.UniqueColm,
                    State = item.State,
                    UnitName = unitName,
                    Amount = item.Amount,
                    NOOfPayment = item.NOOfPayment
                });
            }

            return vmRequests;
        }

        public RequestReportResult BuildRequestReport(CreateRequestReportViewModel model)
        {
            var items = RequestReport(model);
            return new RequestReportResult(items, items.Sum(item => item.Amount));
        }
    }
}
