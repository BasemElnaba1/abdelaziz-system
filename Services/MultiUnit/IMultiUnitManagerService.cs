using HossamFullAuth.ViewModels.MultiUnit;
using System.Collections.Generic;
using HossamFullAuth.ViewModels.Unit;

namespace HossamFullAuth.Services.MultiUnit
{
    public interface IMultiUnitManagerService
    {
        MultiUnitOperationResult CreateNew(ViewMultiUnitViewModel newDairy);
        ViewMultiUnitViewModel? BuildAddViewModel(int contractId);
        void PrepareAddViewModel(ViewMultiUnitViewModel viewModel);
        List<ViewMultiUnitViewModel> GetAllMultiUnits();
        ViewMultiUnitViewModel? Get(int id);
        MultiUnitOperationResult Delete(int id);
        List<ViewMultiUnitViewModel> GetAllUnitsByContractId(int id);
    }
}
