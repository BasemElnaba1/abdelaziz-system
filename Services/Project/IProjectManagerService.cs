using System.Collections;
using System.Collections.Generic;
using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.Owner;
using HossamFullAuth.ViewModels.Project;

namespace HossamFullAuth.Services.Project
{
    public interface IProjectManagerService
    {
        bool CreateNew(CreateProjectViewModel project);
        List<ViewOwnerViewModel> GetAllOwners();
        List<ViewProjectViewModel> GetAllProjects();
        ViewProjectViewModel Get(int id);
        void Edit(EditProjectViewModel project);
        bool Delete(int id);
        IEnumerable<ViewAccountViewModel> GetBankAccountsByOwnersId(int id);
    }
}
