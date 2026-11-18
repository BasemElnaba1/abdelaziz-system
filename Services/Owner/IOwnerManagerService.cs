using HossamFullAuth.ViewModels.Owner;
using System.Collections.Generic;

namespace HossamFullAuth.Services.Owner
{
    public interface IOwnerManagerService
    {
        Task<OwnerOperationResult> CreateNew(CreateOwnerViewModel newOwner);
        List<ViewOwnerViewModel> GetAllOwners();
        OwnerIndexViewModel BuildIndexViewModel();
        ViewOwnerViewModel? Get(int id);
        Task<OwnerOperationResult> Edit(EditOwnerViewModel owner);
        Task<bool> Delete(int id);
        IReadOnlyList<ProjectOwnershipOptionViewModel> GetProjectOwnershipOptions(int? ownerId = null);
        Task<OwnerDashboardViewModel?> GetPortalDashboard(
            string applicationUserId,
            CancellationToken cancellationToken = default);
        Task<OwnerDashboardProjectViewModel?> GetPortalProject(
            string applicationUserId,
            int projectId,
            CancellationToken cancellationToken = default);
    }
}
