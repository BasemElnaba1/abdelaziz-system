using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Employee;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using HossamFullAuth.Data;
using HossamFullAuth.Services.Salary;

namespace HossamFullAuth.Services.Employee
{
    public class EmployeeManagerService : IEmployeeManagerService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ISalaryManagerService _salaryManagerService;

        public EmployeeManagerService(IUnitOfWork unitOfWork, ISalaryManagerService salaryManagerService)
        {
            _unitOfWork = unitOfWork;
            _salaryManagerService = salaryManagerService;
        }

        public ViewEmployeeViewModel CreateWithSalary(CreateEmployeeViewModel employee)
        {
            using var transaction = _unitOfWork.BeginTransaction(System.Data.IsolationLevel.Serializable);
            var created = CreateNew(employee);
            _salaryManagerService.CreateSalaryExpenses(created, employee.Accounts);
            transaction.Commit();
            return created;
        }

        public ViewEmployeeViewModel CreateNew(CreateEmployeeViewModel employee)
        {
            var newEmployee = new HossamFullAuth.Models.Entities.Employee
            {
                Name = employee.Name,
                PhoneNumber = employee.PhoneNumber,
                Salary = employee.Salary,

                //Type = employee.Type,
                //ProjectId = employee.ProjectId,

            };
             var dbEmp = _unitOfWork.EmployeeRepository.Add(newEmployee);
            _unitOfWork.CommitChanges();

            ViewEmployeeViewModel vmEmp = new ViewEmployeeViewModel
            {
                 Id = dbEmp.Id,
                 Salary = dbEmp.Salary,
                 Type = dbEmp.Type,
                 //Project = new ViewModels.Project.ViewProjectViewModel { Id = dbEmp.Project.Id , AccountName = dbEmp.Project.AccountName }
            };

            return vmEmp;
        }

        public void Delete(int id)
        {
            _unitOfWork.EmployeeRepository.SoftDelete(id);
            _unitOfWork.CommitChanges();
        }

        public bool DeleteWithSalary(int id)
        {
            if (!_unitOfWork.EmployeeRepository.IsExist(id)) return false;
            using var transaction = _unitOfWork.BeginTransaction(System.Data.IsolationLevel.Serializable);
            _salaryManagerService.DeleteSalaryExpenses(id);
            Delete(id);
            transaction.Commit();
            return true;
        }

        public void Edit(ViewEmployeeViewModel employee)
        {
            var selectedEmployee = _unitOfWork.EmployeeRepository.Get(employee.Id);
            selectedEmployee.Name = employee.Name;
            selectedEmployee.Salary = employee.Salary;
            selectedEmployee.PhoneNumber = employee.PhoneNumber;
            _unitOfWork.CommitChanges();
        }

        public bool EditWithSalary(ViewEmployeeViewModel employee)
        {
            if (!_unitOfWork.EmployeeRepository.IsExist(employee.Id)) return false;
            using var transaction = _unitOfWork.BeginTransaction(System.Data.IsolationLevel.Serializable);
            Edit(employee);
            _salaryManagerService.EditSalaryExpenses(employee.Id, employee.Salary);
            transaction.Commit();
            return true;
        }

        public List<ViewEmployeeViewModel> GetAllEmployees()
        {
            var employess = _unitOfWork.EmployeeRepository.GetAllNotDeleted();
            var listViewModel = new List<ViewEmployeeViewModel>();
            foreach (var item in employess)
            {

                listViewModel.Add(new ViewEmployeeViewModel
                {
                    Id = item.Id,
                    Name = item.Name,
                    PhoneNumber = item.PhoneNumber,
                    Salary =item.Salary
                });

            }
            return listViewModel;
        }

        public ViewEmployeeViewModel? GetById(int id)
        {
            var employee = _unitOfWork.EmployeeRepository.Get(id);
            if (employee == null) return null;
            return new ViewEmployeeViewModel
            {
                Id = employee.Id,
                Name = employee.Name,
                PhoneNumber = employee.PhoneNumber,
                Salary = employee .Salary
            };
        }
    }
}
