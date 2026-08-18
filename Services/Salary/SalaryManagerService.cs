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

namespace HossamFullAuth.Services.Salary
{
    public class SalaryManagerService : ISalaryManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public SalaryManagerService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public List<Models.Entities.Salaries> ClearSalary(int EmpId , DateTime date)
        {
            var list = _unitOfWork.SalaryRepository.ClearSalary(EmpId, date);

            foreach (var item in list)
            {
                _unitOfWork.BankAccountRepository.SubtractFromAccount(item.BankAccountsId, item.Ammount);
            }
            _unitOfWork.CommitChanges();
            return list;
        }

        public bool ClearAndScheduleNextSalary(int employeeId, DateTime date)
        {
            using var transaction = _unitOfWork.BeginTransaction(System.Data.IsolationLevel.Serializable);
            var salaries = ClearSalary(employeeId, date);
            if (salaries.Count == 0) return false;
            CreateSalaryExpensesAfterPay(salaries);
            transaction.Commit();
            return true;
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
                _unitOfWork.CommitChanges();
            }


           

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
