using HossamFullAuth.ViewModels.Employee;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace HossamFullAuth.Services.Employee
{
    public interface IEmployeeManagerService
    {
        ViewEmployeeViewModel CreateNew(CreateEmployeeViewModel employee);
        List<ViewEmployeeViewModel> GetAllEmployees();
        void Edit(ViewEmployeeViewModel employee);
        void Delete(int id);

        ViewEmployeeViewModel GetById(int id);
    }
}