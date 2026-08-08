using HossamFullAuth.ViewModels.UnitHistory;
using System.Collections.Generic;

namespace HossamFullAuth.Services.UnitHistory
{
    public interface IUnitHistoryManagerService
    {
        bool CreateNew(CreateUnitHistoryViewModel newDairy);
        List<ViewUnitHistoryViewModel> GetAllUnitHistorys();
    }
}