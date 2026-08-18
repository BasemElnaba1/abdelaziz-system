using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Owner.Interfaces
{
using Owner = HossamFullAuth.Models.Entities.Owner;
    public interface IOwnerRepository : IRepository<Owner>
    {
        IEnumerable<Owner> GetRecentOwnerOwners();
        bool InRelations(int id);
        bool IsExist(string name);
        IEnumerable<Owner> GetAllNotDeletedIncludeProjects();
        Task<Owner?> GetWithPortalAccountAsync(int id);
        Task<bool> HasProjectRelationshipsAsync(int id);
        Task<Owner?> GetPortalPortfolioAsync(string applicationUserId);
        Task<bool> IsActivePortalUserAsync(string applicationUserId);
        Task<bool> IsUsablePortalUserAsync(string applicationUserId);
        Task<ProjectOwner?> GetPortalProjectOwnershipAsync(string applicationUserId, int projectId);
        Task<IReadOnlyList<ProjectOwner>> GetPortalProjectOwnershipsAsync(
            string applicationUserId,
            int? projectId = null);
    }
}
