using HossamFullAuth.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;

namespace HossamFullAuth.Repositories.SalaryBounce.Interface
{
using Bounce = HossamFullAuth.Models.Entities.Bounce;
    public interface IBounceRepository : IRepository<Models.Entities.Bounce>
    {
        List<Models.Entities.Bounce> GetAllForEmplyoee(int id);

        void ClearBounce(int empId , DateTime date);

    }
}
