using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Employee;
using HossamFullAuth.ViewModels.Salary;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using HossamFullAuth.Data;
using HossamFullAuth.Services.Core;

namespace HossamFullAuth.Services.Salary
{
    public class SalaryManagerService : ISalaryManagerService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUser? _currentUser;

        public SalaryManagerService(IUnitOfWork unitOfWork, ICurrentUser? currentUser = null)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public List<Models.Entities.Salaries> ClearSalary(int EmpId , DateTime date)
        {
            using var transaction = _unitOfWork.BeginTransaction(System.Data.IsolationLevel.Serializable);
            try
            {
                var list = ClearSalaryCore(EmpId, date);
                _unitOfWork.CommitChanges();
                transaction.Commit();
                return list;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

        public bool ClearAndScheduleNextSalary(int employeeId, DateTime date)
        {
            using var transaction = _unitOfWork.BeginTransaction(System.Data.IsolationLevel.Serializable);
            var salaries = ClearSalaryCore(employeeId, date);
            if (salaries.Count == 0) return false;
            CreateSalaryExpensesAfterPay(salaries);
            transaction.Commit();
            return true;
        }

        private List<Salaries> ClearSalaryCore(int employeeId, DateTime date)
        {
            var list = _unitOfWork.SalaryRepository.ClearSalary(employeeId, date);
            foreach (var item in list)
            {
                if (_unitOfWork.BankAccountTransactionRepository.Exists(
                        BankAccountTransactionType.SalaryPayment, item.Id))
                    throw new InvalidOperationException("This salary already has a ledger payment.");
                var account = _unitOfWork.BankAccountRepository.Get(item.BankAccountsId)
                    ?? throw new InvalidOperationException("The salary Bank Account is unavailable.");
                var before = account.AccountValue;
                account.AccountValue -= item.Ammount;
                item.RequiresBankAccountTransaction = true;
                _unitOfWork.BankAccountRepository.Edit(account);
                var userId = _currentUser?.UserId ?? item.UpdatedByUser;
                _unitOfWork.BankAccountTransactionRepository.Add(
                    new BankAccountTransaction
                    {
                        BankAccount = account,
                        BankAccountId = account.Id,
                        TransactionType = BankAccountTransactionType.SalaryPayment,
                        Direction = BankAccountTransactionDirection.Debit,
                        Amount = item.Ammount,
                        BalanceBefore = before,
                        BalanceAfter = account.AccountValue,
                        TransactionDate = item.Date,
                        Description = $"Salary #{item.Id} payment",
                        Salary = item,
                        SalaryId = item.Id,
                        CreatedByUser = userId,
                        UpdatedByUser = userId
                    });
            }
            return list;
        }

        public void CreateSalaryExpenses(ViewEmployeeViewModel model , List<CreateSalariesViewModel> accounts)
        {
            //Models.Entities.Salaries salaryExp;
            var olddate = DateTime.Now.AddMonths(0);
            DateTime newDate = new DateTime(olddate.Year, olddate.Month, 25,
                0, 0, 0, olddate.Kind);

            foreach (var item in accounts)
            {
                var salaryExp = new Models.Entities.Salaries
                {
                    EmployeeId = model.Id,
                    Percentage = item.Percentage,
                    Ammount = model.Salary * item.Percentage / 100 ,
                    BankAccountsId = item.BankAccountsId,
                    State = "Pending",
                    Date = newDate
                };
                _unitOfWork.SalaryRepository.Add(salaryExp);
                _unitOfWork.CommitChanges();
            }
        }

        public void CreateSalaryExpensesAfterPay(List<Salaries> model)
        {

            if (model.Count == 0) return;

            var olddate = model[0].Date.AddMonths(1);
            DateTime newDate = new DateTime(olddate.Year, olddate.Month, 25,
                0, 0, 0, olddate.Kind);


            foreach (var item in model)
            {
                var salaryExp = new Models.Entities.Salaries
                {
                    EmployeeId = item.EmployeeId,
                    Ammount = item.Employee.Salary * item.Percentage / 100,
                    State = "Pending",
                    Date = newDate,
                    BankAccountsId = item.BankAccountsId,
                    Percentage = item.Percentage
                };

                _unitOfWork.SalaryRepository.Add(salaryExp);
            }
            _unitOfWork.CommitChanges();

        }

        public void DeleteSalaryExpenses(int empId)
        {
            _unitOfWork.SalaryRepository.DeleteSalaryExpenses(empId);
            _unitOfWork.CommitChanges();
        }

        public void EditSalaryExpenses(int empId, decimal ammount)
        {
            _unitOfWork.SalaryRepository.EditSalaryExpenses(empId,ammount);
            _unitOfWork.CommitChanges();
        }

        public List<ViewSalariesViewModel> GetAllForEmployee(int EmpId)
        {
            var salaries = _unitOfWork.SalaryRepository.GetAllForEmployee(EmpId);

            List<ViewSalariesViewModel> vmSalaries = new List<ViewSalariesViewModel>();

            foreach (var item in salaries)
            {
                vmSalaries.Add(new ViewSalariesViewModel
                {
                     AccountName = item.BankAccounts.AccountName,
                     Ammount = item.Ammount,
                     Date = item.Date,
                     Percentage = item.Percentage,
                     State = item.State,
                     Id =item.Id
                });
            }

            return vmSalaries;
        }

        public List<ViewSalariesToPayViewModel> GetSalariesToPay(DateTime Now, DateTime AddWeak)
        {

            decimal salary;
            var dbSalaries = _unitOfWork.SalaryRepository.GetSalariesToPay(Now, AddWeak).ToList();
            List<ViewSalariesToPayViewModel> vmSalaries = new List<ViewSalariesToPayViewModel>();
            foreach (var item in dbSalaries)
            {

                salary = dbSalaries.Where(n => n.EmployeeId == item.EmployeeId).Sum(n => n.Ammount);
                //var bounceList = item.Employee.Bounces.Where(n => n.Date == item.Date).Where(n => n.State == "pending").Where(n => n.IsDeleted == false).ToList();
                //decimal bounce = 0;

                //if (bounceList.Count() > 0)
                //{
                //    foreach (var dbbounce in bounceList)
                //    {
                //        bounce = bounce + dbbounce.Ammount;
                //    }
                //}
                //else
                //{
                //    bounce = 0;
                //}



                vmSalaries.Add(new ViewSalariesToPayViewModel
                {
                     Date = item.Date,
                     Employee = item.Employee.Name,
                     Id = item.Id,
                     EmployeeId = item.Employee.Id,
                     Salary = salary,
                     //Bounce = bounce,
                     //Total = bounce + item.Ammount
                });
            }

            return vmSalaries.GroupBy(n => n.Employee).Select(n => n.First()).ToList();
        }
    }
}
