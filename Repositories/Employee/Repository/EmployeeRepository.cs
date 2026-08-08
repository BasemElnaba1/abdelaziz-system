using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Employee.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;

namespace HossamFullAuth.Repositories.Employee.Repository
{
using Employee = HossamFullAuth.Models.Entities.Employee;
    public class EmployeeRepository : Repository<Models.Entities.Employee> , IEmployeeRepository
    {
        public EmployeeRepository(DbContext context) : base(context)
        {
        }
    }
}
