using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.SalaryBounce.Interface;
using System;
using System.Collections.Generic;
using System.Linq;

namespace HossamFullAuth.Repositories.SalaryBounce.Repository
{
using Bounce = HossamFullAuth.Models.Entities.Bounce;
    public class BounceRepository : Repository<Models.Entities.Bounce>, IBounceRepository
    {
        public BounceRepository(DbContext context) : base(context)
        {
        }

        public void ClearBounce(int empId , DateTime date)
        {
            var bounces = entities.Where(n => n.EmployeeId == empId).Where(n => n.Date == date).ToList();

            foreach (var item in bounces)
            {
                item.State = "Clear";
                _context.SaveChanges();
            }
        }

        public List<Bounce> GetAllForEmplyoee(int id)
        {
            var list = entities.Where(n => n.EmployeeId == id).Where(n => n.IsDeleted == false).ToList();
            return list;
        }
    }
}
