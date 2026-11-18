using HossamFullAuth.ViewModels.Tenant;
using System.Collections.Generic;

namespace HossamFullAuth.Services.Tenant
{
    public interface ITenantManagerService
    {
        TenantOperationResult CreateNew(CreateTenantViewModel tenant);
        List<ViewTenantViewModel> GetAllTenants();
        TenantIndexViewModel BuildIndexViewModel();
        ViewTenantViewModel? Get(int id);
        TenantOperationResult Edit(EditTenantViewModel tenant);
        bool Delete(int id);
    }
}
