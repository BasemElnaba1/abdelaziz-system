using HossamFullAuth.ViewModels.Owner;
using System.Collections.Generic;

namespace HossamFullAuth.Services.Owner
{
    public interface IOwnerManagerService
    {
        bool CreateNew(CreateOwnerViewModel newDairy);
        List<ViewOwnerViewModel> GetAllOwners();
        ViewOwnerViewModel Get(int id);
        void Edit(EditOwnerViewModel owner);
        bool Delete(int id);
    }
}
