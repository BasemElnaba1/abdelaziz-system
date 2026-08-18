using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Expenses.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace HossamFullAuth.Repositories.Expenses.Repository
{
using BankAccounts = HossamFullAuth.Models.Entities.BankAccounts;
using Expenses = HossamFullAuth.Models.Entities.Expenses;
using Project = HossamFullAuth.Models.Entities.Project;
using Request = HossamFullAuth.Models.Entities.Request;
using Supplier = HossamFullAuth.Models.Entities.Supplier;
using SupplierContract = HossamFullAuth.Models.Entities.SupplierContract;
using TypeOfService = HossamFullAuth.Models.Entities.TypeOfService;
using Unit = HossamFullAuth.Models.Entities.Unit;
    public class ExpensesRepository : Repository<Models.Entities.Expenses>, IExpensesRepository
    {
        public ExpensesRepository(DbContext context) : base(context)
        {
        }

        public void ChangeDeleteSatatforExpensesByContract(int? id)
        {
            var list = entities.Where(n => n.SupplierContractId == id).ToList();
            foreach (var item in list)
            {
                item.IsDeleted = !item.IsDeleted;
                item.UpdatedDate = DateTime.Now;
            }
        }

        public void ChangeDeleteSatatforExpensesByRequest(int? id)
        {
            var list = entities.Where(n => n.RequestId == id).ToList();
            foreach (var item in list)
            {
                item.IsDeleted = !item.IsDeleted;
                item.UpdatedDate = DateTime.Now;
            }
        }

        public void DeleteAllExpensesForContract(int? id)
        {
            entities.RemoveRange(entities.Where(n => n.SupplierContractId == id).Where(n => n.IsDone == false));
        }

        public void DeleteAllExpensesForRequest(int? id)
        {
            entities.RemoveRange(entities.Where(n => n.RequestId == id).Where(n => n.IsDone == false));
        }


        public IEnumerable<Models.Entities.Expenses> GetExpensesForContract(int? id)
        {
            return entities.Include(n => n.SupplierContract).Where(n => n.SupplierContractId == id);
        }

        public IEnumerable<Models.Entities.Expenses> GetExpensesForRequest(int? id)
        {
            return entities.Include(n => n.Request).Where(n => n.RequestId == id);
        }

        public IEnumerable<Models.Entities.Expenses> RBySupplier(CreateExpensesReportViewModel model)
        {
            Expression<Func<Models.Entities.Expenses, bool>> supplierFilter;
            Expression<Func<Models.Entities.Expenses, bool>> projectFilter;
            Expression<Func<Models.Entities.Expenses, bool>> unitFilter;
            Expression<Func<Models.Entities.Expenses, bool>> stateFilter;
            Expression<Func<Models.Entities.Expenses, bool>> AccountFilter;
            Expression<Func<Models.Entities.Expenses, bool>> dateFilter = n => n.Date >= model.FromDate &&
            n.Date <= model.ToDate;


            switch (model.SupplierId)
            {
                case 0:
                    supplierFilter = n => true;
                    break;
                default:
                    supplierFilter = n => n.SupplierContract.SupplierId == model.SupplierId || n.Request.SupplierId == model.SupplierId;
                    break;
            }
            switch (model.Account)
            {
                case 0:
                    AccountFilter = n => true;
                    break;
                default:
                    AccountFilter = n => n.BankAccountsId == model.Account;
                    break;
            }
            switch (model.ProjectId)
            {
                case 0:
                    projectFilter = n => true;
                    break;
                default:
                    projectFilter = n => n.Request.ProjectId == model.ProjectId && n.Request.Type == "project" || n.SupplierContract.ProjectId == model.ProjectId ;
                    break;
            }
            switch (model.UnitId)
            {
                case 0:
                    unitFilter = n => true;
                    break;
                default:
                    unitFilter = n => n.Request.UnitId == model.UnitId;
                    break;
            }
            switch (model.State)
            {
                case "clear":
                    stateFilter = n => n.IsDone == true;
                    break;
                case "notClear":
                    stateFilter = n => n.IsDone == false;
                    break;
                default:
                    stateFilter = n => true;
                    break;
            }

            var list = entities.Include(n => n.SupplierContract).Include(n => n.SupplierContract.Supplier).Include(n =>n.SupplierContract.Project)
                .Include(n => n.Request).Include(n => n.Request.Supplier)
                .Include(n => n.Request.Project)
                .Include(n => n.Request.Unit)
                .Include(n => n.BankAccounts)
                .Where(supplierFilter)
                .Where(projectFilter)
                .Where(unitFilter)
                .Where(dateFilter)
                .Where(stateFilter)
                .Where(AccountFilter)
                .Where(n =>n.IsDeleted == false)
                .ToList();
            return list;
        }
        public IEnumerable<Models.Entities.Expenses> GetContractExpensesForProject(CreateProjectExpensesReportViewModel model)
        {
            return entities
                .Where(n => n.SupplierContract.ProjectId == model.ProjectId)
                .Where(n => n.Date >= model.FromDate && n.Date <= model.ToDate)
                .Where(n => n.IsDone ==true);
        }

        public IEnumerable<Models.Entities.Expenses> GetRequestExpensesForProject(CreateProjectExpensesReportViewModel model)
        {
            return entities.Include(n => n.Request)
                .Where(n => n.Request.Type == "project")
                .Where(n => n.Request.ProjectId == model.ProjectId)
                .Where(n => n.Date >= model.FromDate && n.Date <= model.ToDate)
                .Where(n => n.IsDone == true);
        }

        public IEnumerable<Models.Entities.Expenses> GetExpensesForUnit(CreateProjectExpensesReportViewModel model)
        {
            return entities.Include(n => n.Request)
                .Where(n => n.Request.UnitId == model.UnitId)
                .Where(n => n.Date >= model.FromDate && n.Date <= model.ToDate)
                .Where(n => n.IsDone == true);
        }

        public IEnumerable<Models.Entities.Expenses> GetExpensesForSupplier(CreateSupplierExpensesReportViewModel model)
        {
            return entities
                .Include(n => n.SupplierContract)
                .Include(n => n.Request)
                .Include(n => n.Request.Project)
                .Include(n => n.Request.Unit)
                .Include(n => n.SupplierContract.Project)
                //.Include(n => n.Request.Supplier.TypeOfService)
                //.Include(n => n.SupplierContract.Supplier.TypeOfService)
                .Where(n => n.Request.SupplierId == model.SupplierId || n.SupplierContract.SupplierId == model.SupplierId)
                .Where(n => n.Date >= model.FromDate && n.Date <= model.ToDate)
                .Where(n => n.IsDone == true);
        }

        public IEnumerable<Models.Entities.Expenses> GetExpensesToPay(DateTime Now, DateTime AddMonths)
        {
            return entities
                .Include(n => n.SupplierContract.Supplier)
                .Include(n => n.Request.Supplier)
                .Where(n => n.IsDone == false)
                .Where(n => n.Date <= AddMonths).OrderByDescending(n => n.Date);
        }


        #region ClearExpenses
        public Models.Entities.Expenses ClearExpenses(int expensesId, int bankAccountId)
        {
            var expenses = entities.FirstOrDefault(n => n.Id == expensesId)
                ?? throw new InvalidOperationException("The expense no longer exists.");
            expenses.IsDone = true;
            expenses.BankAccountsId = bankAccountId;
            return expenses;
        }

        public Models.Entities.Expenses GetExpensesToClear(int id)
        {
            return entities
                .Include(n => n.Request)
                .Include(n => n.SupplierContract)
                .Include(n => n.Request.Project)
                .Include(n => n.SupplierContract.Project)
                .FirstOrDefault(n => n.Id == id);
        }

        public Models.Entities.Expenses UnClearExpenses(int id)
        {
            var expenses = entities.FirstOrDefault(n => n.Id == id)
                ?? throw new InvalidOperationException("The expense no longer exists.");
            expenses.IsDone = false;
            return expenses;
        }
        #endregion

        public IEnumerable<Models.Entities.Expenses> DebitsReport(CreateDebitsReportViewModel model)
        {
            var list = entities
                        .Where(n => n.IsDeleted == false)
                        .Where(n => n.SupplierContract.ProjectId == model.ProjectId || n.Request.ProjectId == model.ProjectId)
                        .Where(n => n.BankAccountsId == model.AccountId)
                        .Where(n => n.Date >= model.FromDate && n.Date <= model.ToDate)
                        .Include(n => n.SupplierContract.Project)
                        .Include(n => n.Request.Project)
                        .Include(n => n.BankAccounts);

            return list;
        }

        public IEnumerable<Models.Entities.Expenses> GetRefundMoneyExpensesForUnit(CreateProjectExpensesReportViewModel model)
        {
            return entities.Include(n => n.Request)
                           .Where(n => n.Request.UnitId == model.UnitId)
                           .Where(n => n.Date >= model.FromDate && n.Date <= model.ToDate)
                           .Where(n => n.Request.SupplierId == 1008)
                           .Where(n => n.IsDone == true);
        }

        public IEnumerable<Models.Entities.Expenses> GetExpensesWithoutRefundMoneyForUnit(CreateProjectExpensesReportViewModel model)
        {
            return entities.Include(n => n.Request)
                                       .Where(n => n.Request.UnitId == model.UnitId)
                                       .Where(n => n.Date >= model.FromDate && n.Date <= model.ToDate)
                                       .Where(n => n.Request.SupplierId != 1008)
                                       .Where(n => n.IsDone == true);
        }
    }
}
