using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Unit.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Unit.Repository
{
using Owner = HossamFullAuth.Models.Entities.Owner;
using Project = HossamFullAuth.Models.Entities.Project;
using Unit = HossamFullAuth.Models.Entities.Unit;
    public class UnitRepository : Repository<Unit>, IUnitRepository
    {
        public UnitRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<Unit> GetAllEmptyUnit(int projectId)
        {
            return entities.Include(d => d.Project).Include(c => c.Project.Owner)
                .Where(w => !w.IsDeleted && w.State == Models.Enums.UnitState.Vacant && w.Project.Id == projectId)
                .OrderBy(o => o.CreateDate).ToList();
        }

        public IEnumerable<Unit> GetAllOccupiesUnits()
        {
            return entities.Include(d => d.Project).Include(c => c.Project.Owner)
                .Where(w => !w.IsDeleted && w.State == Models.Enums.UnitState.Occupied).OrderBy(o => o.CreateDate)
                .ToList();
        }

        public IEnumerable<Unit> GetAllOccupiesUnits(int id)
        {
            return entities.Include(d => d.Project)
                .Where(w => !w.IsDeleted && w.State == Models.Enums.UnitState.Occupied && w.ProjectId == id)
                .OrderBy(o => o.CreateDate).ToList();
        }

        public IEnumerable<Unit> GetRecentUnit()
        {
            return entities.Include(d => d.Project).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();

        }

        public int NoVacantsUnits()
        {
            return entities.Count(w => !w.IsDeleted && w.State == Models.Enums.UnitState.Vacant);
        }

        public IEnumerable<Unit> GetAllNotDeletedIncludeProjectAndOwner()
        {
            return entities.Include(u => u.Project).Include(p => p.Project.Owner).Where(ww => !ww.IsDeleted).ToList();
        }

        public IEnumerable<Unit> UnitsByProject(int id)
        {
            return entities.Where(n => n.ProjectId == id && !n.IsDeleted);
        }
        public Unit GetIncludeProjectAndOwner(int id)
        {
            return entities.Include(p => p.Project).Include(p => p.Project.Owner)
                .FirstOrDefault(f => f.IsDeleted == false && f.Id == id);
        }

        public IEnumerable<Unit> GetAllUnitbyProjectId(int id)
        {
            return entities.AsEnumerable().Where(w => !w.IsDeleted && w.ProjectId == id).ToList();
        }

        public IEnumerable<Unit> GetAllOccupiesUnitsByProject(int id)
        {
            return entities.Include(d => d.Project)
                .Where(w => !w.IsDeleted && w.ProjectId == id && w.State == Models.Enums.UnitState.Occupied &&
                            w.ProjectId == id).OrderBy(o => o.CreateDate).ToList();
        }
    }
}
