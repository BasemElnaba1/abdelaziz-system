using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Employee;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using HossamFullAuth.Data;

namespace HossamFullAuth.Services.Employee
{
    public class EmployeeManagerService : IEmployeeManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public EmployeeManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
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
            _unitOfWork.EmployeeRepository.Remove(id);
            _unitOfWork.CommitChanges();
        }

        public void Edit(ViewEmployeeViewModel employee)
        {
            var selectedEmployee = _unitOfWork.EmployeeRepository.Get(employee.Id);
            selectedEmployee.Name = employee.Name;
            selectedEmployee.Salary = employee.Salary;
            selectedEmployee.PhoneNumber = employee.PhoneNumber;
            _unitOfWork.CommitChanges();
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

        public ViewEmployeeViewModel GetById(int id)
        {
            var employee = _unitOfWork.EmployeeRepository.Get(id);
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