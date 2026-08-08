using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Cheque.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Cheque.Repository
{
using Cheque = HossamFullAuth.Models.Entities.Cheque;
    public class ChequeRepository : Repository<Cheque>, IChequeRepository
    {
        public ChequeRepository(DbContext context) : base(context)
        {
        }

        public Cheque Get(int? chequeId)
        {
            return entities.Find(chequeId);
        }

        public IEnumerable<Cheque> GetRecentCheques()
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
