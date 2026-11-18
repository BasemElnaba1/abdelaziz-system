using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Owner.Interfaces;
using System.Collections.Generic;
using System.Linq;
using ContractEntity = HossamFullAuth.Models.Entities.Contract;
using ChequeEntity = HossamFullAuth.Models.Entities.Cheque;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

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

        public Task<ViewModels.Owner.OwnerPortalHeaderQueryModel?> GetPortalHeaderAsync(
            string applicationUserId,
            CancellationToken cancellationToken = default) => PortalOwners(applicationUserId)
            .AsNoTracking()
            .Select(owner => new ViewModels.Owner.OwnerPortalHeaderQueryModel(
                owner.Name,
                owner.ApplicationUser!.Email ?? string.Empty))
            .SingleOrDefaultAsync(cancellationToken);

        public Task<bool> IsActivePortalUserAsync(string applicationUserId) => entities
            .AsNoTracking()
            .AnyAsync(owner => !owner.IsDeleted
                               && owner.PortalAccessEnabled
                               && owner.ApplicationUserId == applicationUserId);

        public Task<bool> IsUsablePortalUserAsync(string applicationUserId) =>
            PortalOwners(applicationUserId).AsNoTracking().AnyAsync();

        public async Task<IReadOnlyList<ViewModels.Owner.OwnerPortalProjectQueryModel>> GetPortalProjectsAsync(
            string applicationUserId,
            int? projectId = null,
            CancellationToken cancellationToken = default) => await _context.Set<ProjectOwner>()
            .AsNoTracking()
            .Where(ownership => !ownership.Project.IsDeleted
                                && !ownership.Owner.IsDeleted
                                && ownership.Owner.PortalAccessEnabled
                                && ownership.Owner.ApplicationUserId == applicationUserId
                                && ownership.Owner.ApplicationUser != null
                                && ownership.Owner.ApplicationUser.EmailConfirmed
                                && ownership.Owner.ApplicationUser.LockoutEnd == null
                                && (!projectId.HasValue || ownership.ProjectId == projectId.Value))
            .OrderBy(ownership => ownership.Project.Name)
            .Select(ownership => new ViewModels.Owner.OwnerPortalProjectQueryModel(
                ownership.ProjectId,
                ownership.Project.Name,
                ownership.Project.PrpNo,
                ownership.Project.Address,
                ownership.Project.Emirates,
                ownership.OwnershipPercentage,
                ownership.Project.Units.Count(unit => !unit.IsDeleted),
                ownership.Project.Units.Count(unit => !unit.IsDeleted
                                                       && unit.State == Models.Enums.UnitState.Occupied),
                ownership.Project.Units.Count(unit => !unit.IsDeleted
                                                       && unit.State == Models.Enums.UnitState.Vacant)))
            .ToListAsync(cancellationToken);

        public async Task<ViewModels.Owner.OwnerPortalSummaryQueryModel> GetPortalSummaryAsync(
            string applicationUserId,
            DateTime asOfDate,
            CancellationToken cancellationToken = default)
        {
            var ownerProjectIds = _context.Set<ProjectOwner>()
                .Where(ownership => !ownership.Project.IsDeleted
                                    && !ownership.Owner.IsDeleted
                                    && ownership.Owner.PortalAccessEnabled
                                    && ownership.Owner.ApplicationUserId == applicationUserId
                                    && ownership.Owner.ApplicationUser != null
                                    && ownership.Owner.ApplicationUser.EmailConfirmed
                                    && ownership.Owner.ApplicationUser.LockoutEnd == null)
                .Select(ownership => ownership.ProjectId);

            var expiredContracts = await _context.Set<ContractEntity>()
                .AsNoTracking()
                .CountAsync(contract => !contract.IsDeleted
                                        && !contract.Unit.IsDeleted
                                        && ownerProjectIds.Contains(contract.Unit.ProjectId)
                                        && contract.ContractState == Models.Enums.ContractState.New
                                        && contract.EndDate < asOfDate.Date,
                    cancellationToken);

            var returnedCheques = await _context.Set<ChequeEntity>()
                .AsNoTracking()
                .CountAsync(cheque => !cheque.IsDeleted
                                      && cheque.Status == Models.Enums.ChequeStatus.Returned
                                      && (_context.Set<PaymentEntity>().Any(payment =>
                                              !payment.IsDeleted
                                              && payment.ChqeueId == cheque.Id
                                              && !payment.Contract.IsDeleted
                                              && !payment.Contract.Unit.IsDeleted
                                              && ownerProjectIds.Contains(payment.Contract.Unit.ProjectId))
                                          || _context.Set<ContractEntity>().Any(contract =>
                                              !contract.IsDeleted
                                              && contract.Deposit.ChequeId == cheque.Id
                                              && !contract.Unit.IsDeleted
                                              && ownerProjectIds.Contains(contract.Unit.ProjectId))),
                    cancellationToken);

            return new ViewModels.Owner.OwnerPortalSummaryQueryModel(
                returnedCheques,
                expiredContracts);
        }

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
