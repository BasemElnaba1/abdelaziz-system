using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.ChequeWithOutDate.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.ChequeWithOutDate.Repository
{
using ChequeWithOutDate = HossamFullAuth.Models.Entities.ChequeWithOutDate;
    public class ChequeWithOutDateRepository : Repository<ChequeWithOutDate>, IChequeWithOutDateRepository
    {
        public ChequeWithOutDateRepository(DbContext context) : base(context)
        {
        }

        public ChequeWithOutDate Get(int? chequeWithOutDateId)
        {
            return entities.Find(chequeWithOutDateId);
        }

        public IEnumerable<ChequeWithOutDate> GetRecentChequeWithOutDates()
        {
            return entities.Include(d => d.Amount).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();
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
