using HossamFullAuth.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;

namespace HossamFullAuth.Repositories.Employee.Interfaces
{
using Employee = HossamFullAuth.Models.Entities.Employee;
    public interface IEmployeeRepository : IRepository<Models.Entities.Employee>
    {
    }
}
