using HossamFullAuth.ViewModels.MultiUnit;
using System.Collections.Generic;
using HossamFullAuth.ViewModels.Unit;

namespace HossamFullAuth.Services.MultiUnit
{
    public interface IMultiUnitManagerService
    {
        bool CreateNew(ViewMultiUnitViewModel newDairy);
        List<ViewMultiUnitViewModel> GetAllMultiUnits();
        ViewMultiUnitViewModel Get(int id);
        bool Delete(int id);
        List<ViewMultiUnitViewModel> GetAllUnitsByContractId(int id);
    }
}
