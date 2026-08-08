using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Salary.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace HossamFullAuth.Repositories.Salary.Repository
{
using BankAccounts = HossamFullAuth.Models.Entities.BankAccounts;
using Employee = HossamFullAuth.Models.Entities.Employee;
using Expenses = HossamFullAuth.Models.Entities.Expenses;
using Salaries = HossamFullAuth.Models.Entities.Salaries;
    public class SalaryRepository : Repository<Models.Entities.Salaries>, ISalaryRepository
    {
        public SalaryRepository(DbContext context) : base(context)
        {
        }

        public List<Salaries> ClearSalary(int EmpId , DateTime date)
        {
            var salary = entities.Include(n => n.Employee).Where(n => n.EmployeeId == EmpId).Where(n => n.Date == date).Where(n => n.State == "Pending").ToList();
            foreach (var item in salary)
            {
                item.State = "Clear";
                _context.SaveChanges();
            }
            return salary;
        }

        public void DeleteSalaryExpenses(int empId)
        {
            var salary = entities.Where(n => n.EmployeeId == empId).Where(n => n.State == "Pending");
            foreach (var item in salary)
            {
                item.IsDeleted = true;
                _context.SaveChanges();

            }
        }

        public void EditSalaryExpenses(int empId, decimal ammount)
        {
            var salary = entities.Where(n => n.EmployeeId == empId).Where(n => n.State == "Pending").ToList();
            foreach (var item in salary)
            {
                item.Ammount = ammount * item.Percentage / 100;
                _context.SaveChanges();
            }
        }

        public List<Salaries> GetAllForEmployee(int EmpId)
        {
            var list = entities.Include(nameof=>nameof.BankAccounts).Where(n => n.EmployeeId == EmpId).Where(n => n.IsDeleted == false).ToList();
            return list;
        }

        public IEnumerable<Salaries> GetSalariesToPay(DateTime Now, DateTime AddWeak)
        {
            return entities
                .Include(n => n.Employee)
                .Include(n => n.Employee.Bounces)
                .Where(n => n.IsDeleted == false)
                .Where(n => n.Employee.IsDeleted == false)
                .Where(n => n.State == "Pending")
                .Where(n => n.Date <= Now).OrderByDescending(n => n.Date);
        }

        public IEnumerable<Salaries> RByDate(CreateExpensesReportViewModel model)
        {
            Expression<Func<Models.Entities.Salaries, bool>> stateFilter;
            Expression<Func<Models.Entities.Salaries, bool>> AccountFilter;
            Expression<Func<Models.Entities.Salaries, bool>> dateFilter = n => n.Date >= model.FromDate &&
            n.Date <= model.ToDate;

            switch (model.State)
            {
                case "clear":
                    stateFilter = n => n.State == "Clear";
                    break;
                case "notClear":
                    stateFilter = n => n.State == "Pending";
                    break;
                default:
                    stateFilter = n => true;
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

            var list = entities.Include(n => n.BankAccounts).Include(n => n.Employee)
                .Where(dateFilter)
                .Where(AccountFilter)
                .Where(n => n.IsDeleted == false)
                .Where(stateFilter).ToList();
            return list;
        }
    }
}


        
