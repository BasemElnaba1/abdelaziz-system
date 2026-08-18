using System.Collections;
using System.Collections.Generic;
using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.Owner;
using HossamFullAuth.ViewModels.Project;

namespace HossamFullAuth.Services.Project
{
    public interface IProjectManagerService
    {
        ProjectOperationResult CreateNew(CreateProjectViewModel project);
        CreateProjectViewModel BuildCreateViewModel();
        void PrepareCreateViewModel(CreateProjectViewModel project);
        void PrepareEditViewModel(EditProjectViewModel project);
        List<ViewOwnerViewModel> GetAllOwners();
        List<ViewProjectViewModel> GetAllProjects();
        ProjectIndexViewModel BuildIndexViewModel();
        ViewProjectViewModel? Get(int id);
        EditProjectViewModel? GetForEdit(int id);
        ProjectOperationResult Edit(EditProjectViewModel project);
        bool Delete(int id);
        IEnumerable<ViewAccountViewModel> GetBankAccountsByOwnersId(int id);
    }
}
