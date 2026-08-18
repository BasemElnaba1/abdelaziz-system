using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Project.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Project.Repository
{
using BankAccounts = HossamFullAuth.Models.Entities.BankAccounts;
using Owner = HossamFullAuth.Models.Entities.Owner;
using Project = HossamFullAuth.Models.Entities.Project;
    public class ProjectRepository : Repository<Project>, IProjectRepository
    {
        public ProjectRepository(DbContext context) : base(context)
        {
        }

        public bool InRelations(int id)
        {
            // ReSharper disable once PossibleNullReferenceException
            return entities.FirstOrDefault(p => p.Id == id && p.IsDeleted == false).Units
                       .Count(u => u.IsDeleted == false) > 0;
        }

        public IEnumerable<Project> GetRecentProjects()
        {
            return entities.Include(d => d.Owner).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();

        }

        public IEnumerable<Project> GetAllProjectHavingEmptyUnits()
        {
            return entities.Include(d => d.Owner).Include(u => u.Units)
                .Where(p => !p.IsDeleted && p.Units.Any(u => !u.IsDeleted && u.State == Models.Enums.UnitState.Vacant))
                .ToList();
        }

        public Project GetProjectIncludeOwner(int id)
        {
            return entities.Include(p => p.Owner).Include(p => p.BankAccounts)
                .Include(p => p.ProjectOwners).ThenInclude(ownership => ownership.Owner)
                .FirstOrDefault(p => p.IsDeleted == false && p.Id == id);
        }

        public IEnumerable<Project> GetAllIncludeOwners()
        {
            return entities.Include(o => o.Owner).Where(p => p.IsDeleted == false).ToList();
        }

        public void RemoveOwnership(ProjectOwner ownership)
        {
            _context.Set<ProjectOwner>().Remove(ownership);
        }

        public IEnumerable<Project> GetAllWithOwnerships() => entities
            .AsNoTracking()
            .Include(project => project.ProjectOwners)
                .ThenInclude(ownership => ownership.Owner)
            .Where(project => !project.IsDeleted)
            .OrderBy(project => project.Name)
            .ToList();
    }
}
