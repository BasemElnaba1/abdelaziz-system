using System.Collections;
using HossamFullAuth.ViewModels.Owner;
using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.Unit;
using System.Collections.Generic;
using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.UnitHistory;

namespace HossamFullAuth.Services.Unit
{
    public interface IUnitManagerService
    {
        UnitOperationResult CreateNew(CreateUnitViewModel unit);
        UnitIndexViewModel? BuildIndexViewModel(int? propertyId);
        CreateUnitViewModel? BuildCreateViewModel(int? propertyId);
        void PrepareCreateViewModel(CreateUnitViewModel unit);
        UnitProjectDetailsOptions BuildProjectDetailsOptions();
        List<ViewUnitViewModel> GetAllUnits();
        List<ViewProjectViewModel> GetAllProjects();
        ViewUnitViewModel? Get(int id);
        UnitOperationResult Edit(EditUnitViewModel unit);
        bool Delete(int id);
        List<ViewOwnerViewModel> GetAllOwners();
        List<ViewUnitHistoryViewModel> GetUnitHistory(int id);
        IEnumerable<ViewAccountViewModel> GetBankAccountsByOwnersId(int id);

    }
}
