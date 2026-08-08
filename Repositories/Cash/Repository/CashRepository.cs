using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Cash.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Cash.Repository
{
using Cash = HossamFullAuth.Models.Entities.Cash;
    public class CashRepository : Repository<Cash>, ICashRepository
    {
        public CashRepository(DbContext context) : base(context)
        {
        }

        public Cash Get(int? cashId)
        {
            return entities.Find(cashId);
        }

        public IEnumerable<Cash> GetRecentCashs()
        {
            return entities.Include(d => d.DateInsideAccount).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();
        }

        //public bool InRelations(int id)
        //{
        //    return entities.Where(p => p.Id == id && p.IsDeleted == false).FirstOrDefault().Projects.Where(pro=>pro.IsDeleted==false).ToList().Count > 0;
        //}
        //public bool IsExist(string name)
        //{
        //    return entities.Any(a => a.Name == name && a.IsDeleted == false);
        //}
    }
}
