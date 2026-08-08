using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Owner.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Owner.Repository
{
using Owner = HossamFullAuth.Models.Entities.Owner;
    public class OwnerRepository : Repository<Owner>, IOwnerRepository
    {
        public OwnerRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<Owner> GetRecentOwnerOwners()
        {
            return entities.Include(d => d.Projects).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();
        }

        public bool InRelations(int id)
        {
            // ReSharper disable once PossibleNullReferenceException
            return entities.FirstOrDefault(p => p.Id == id && p.IsDeleted == false)
                       .Projects.Count(pro => pro.IsDeleted == false) > 0;
        }

        public bool IsExist(string name)
        {
            return entities.Any(a => a.Name == name && a.IsDeleted == false);
        }

        public IEnumerable<Owner> GetAllNotDeletedIncludeProjects()
        {
            return entities.Include(p => p.Projects).Where(ww => !ww.IsDeleted).ToList();
        }
    }
}
