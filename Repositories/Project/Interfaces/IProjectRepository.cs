using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Project.Interfaces
{
using Project = HossamFullAuth.Models.Entities.Project;
    public interface IProjectRepository : IRepository<Project>
    {
        IEnumerable<Project> GetRecentProjects();
        bool InRelations(int id);
        IEnumerable<Project> GetAllProjectHavingEmptyUnits();
        Project GetProjectIncludeOwner(int id);
        IEnumerable<Project> GetAllIncludeOwners();
        void RemoveOwnership(ProjectOwner ownership);
        IEnumerable<Project> GetAllWithOwnerships();
        Task<int> CountActiveAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ViewModels.Report.MainReportProjectOptionViewModel>>
            GetMainReportOptionsAsync(CancellationToken cancellationToken = default);
    }
}
