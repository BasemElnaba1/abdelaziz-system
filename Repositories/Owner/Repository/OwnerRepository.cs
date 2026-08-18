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
            return OwnerPortfolioQuery().OrderBy(owner => owner.CreateDate).ToList();
        }

        public bool InRelations(int id)
        {
            return entities.Any(owner => owner.Id == id
                                         && !owner.IsDeleted
                                         && (owner.Projects.Any(project => !project.IsDeleted)
                                             || owner.ProjectOwners.Any()));
        }

        public bool IsExist(string name)
        {
            return entities.Any(a => a.Name == name && a.IsDeleted == false);
        }

        public IEnumerable<Owner> GetAllNotDeletedIncludeProjects()
        {
            return OwnerPortfolioQuery().ToList();
        }

        public Task<Owner?> GetWithPortalAccountAsync(int id) => entities
            .Include(owner => owner.ApplicationUser)
            .SingleOrDefaultAsync(owner => owner.Id == id && !owner.IsDeleted);

        public async Task<bool> HasProjectRelationshipsAsync(int id) =>
            await _context.Set<Models.Entities.Project>()
                .AnyAsync(project => !project.IsDeleted && project.OwnerId == id)
            || await _context.Set<ProjectOwner>().AnyAsync(ownership => ownership.OwnerId == id);

        public Task<Owner?> GetPortalPortfolioAsync(string applicationUserId) =>
            PortalOwners(applicationUserId)
                .Include(owner => owner.ApplicationUser)
                .Include(owner => owner.ProjectOwners)
                    .ThenInclude(ownership => ownership.Project)
                        .ThenInclude(project => project.Units)
                .AsNoTracking()
                .SingleOrDefaultAsync();

        public Task<bool> IsActivePortalUserAsync(string applicationUserId) => entities
            .AsNoTracking()
            .AnyAsync(owner => !owner.IsDeleted
                               && owner.PortalAccessEnabled
                               && owner.ApplicationUserId == applicationUserId);

        public Task<bool> IsUsablePortalUserAsync(string applicationUserId) =>
            PortalOwners(applicationUserId).AsNoTracking().AnyAsync();

        public Task<ProjectOwner?> GetPortalProjectOwnershipAsync(
            string applicationUserId,
            int projectId) => _context.Set<ProjectOwner>()
            .Include(ownership => ownership.Project)
                .ThenInclude(project => project.Units)
            .AsNoTracking()
            .Where(ownership => ownership.ProjectId == projectId
                                && !ownership.Project.IsDeleted
                                && !ownership.Owner.IsDeleted
                                && ownership.Owner.PortalAccessEnabled
                                && ownership.Owner.ApplicationUserId == applicationUserId
                                && ownership.Owner.ApplicationUser != null
                                && ownership.Owner.ApplicationUser.EmailConfirmed
                                && ownership.Owner.ApplicationUser.LockoutEnd == null)
            .SingleOrDefaultAsync();

        public async Task<IReadOnlyList<ProjectOwner>> GetPortalProjectOwnershipsAsync(
            string applicationUserId,
            int? projectId = null) => await _context.Set<ProjectOwner>()
            .AsNoTracking()
            .Where(ownership => !ownership.Project.IsDeleted
                                && !ownership.Owner.IsDeleted
                                && ownership.Owner.PortalAccessEnabled
                                && ownership.Owner.ApplicationUserId == applicationUserId
                                && ownership.Owner.ApplicationUser != null
                                && ownership.Owner.ApplicationUser.EmailConfirmed
                                && ownership.Owner.ApplicationUser.LockoutEnd == null
                                && (!projectId.HasValue || ownership.ProjectId == projectId.Value))
            .ToListAsync();

        private IQueryable<Owner> PortalOwners(string applicationUserId) => entities
            .Where(owner => !owner.IsDeleted
                            && owner.PortalAccessEnabled
                            && owner.ApplicationUserId == applicationUserId
                            && owner.ApplicationUser != null
                            && owner.ApplicationUser.EmailConfirmed
                            && owner.ApplicationUser.LockoutEnd == null);

        private IQueryable<Owner> OwnerPortfolioQuery() => entities
            .Include(owner => owner.ApplicationUser)
            .Include(owner => owner.ProjectOwners)
                .ThenInclude(ownership => ownership.Project)
                    .ThenInclude(project => project.Units)
            .Where(owner => !owner.IsDeleted);
    }
}
