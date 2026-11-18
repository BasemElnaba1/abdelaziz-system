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
        Task<ViewModels.Owner.OwnerPortalHeaderQueryModel?> GetPortalHeaderAsync(
            string applicationUserId,
            CancellationToken cancellationToken = default);
        Task<bool> IsActivePortalUserAsync(string applicationUserId);
        Task<bool> IsUsablePortalUserAsync(string applicationUserId);
        Task<IReadOnlyList<ViewModels.Owner.OwnerPortalProjectQueryModel>> GetPortalProjectsAsync(
            string applicationUserId,
            int? projectId = null,
            CancellationToken cancellationToken = default);
        Task<ViewModels.Owner.OwnerPortalSummaryQueryModel> GetPortalSummaryAsync(
            string applicationUserId,
            DateTime asOfDate,
            CancellationToken cancellationToken = default);
    }
}
